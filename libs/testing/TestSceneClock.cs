using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// A deterministic, adjustable frame-based clock for <see cref="TestScene"/> execution,
/// supporting playback rate scaling, pausing, seeking, manual frame stepping, and optional fixed frame deltas.
/// </summary>
public sealed class TestSceneClock : IFrameBasedClock, IAdjustableClock
{
    /// <summary>
    /// Default upper bound applied to real-time frame deltas in milliseconds to prevent large jumps across pauses or stalls.
    /// </summary>
    public const double DEFAULT_MAX_FRAME_DELTA_MS = 100.0;

    private readonly TimeProvider timeProvider;
    private readonly IClock? source;
    private readonly Lock gate = new();
    private readonly double millisecondsPerTick;

    private double currentTime;
    private double rate = 1.0;
    private double maxFrameDeltaMs = DEFAULT_MAX_FRAME_DELTA_MS;
    private double? fixedFrameDeltaMs;
    private double queuedStepDeltaMs;
    private double lastSourceTime;
    private long lastTimestamp;
    private bool isRunning;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneClock"/> class.
    /// </summary>
    /// <param name="source">
    /// Optional external <see cref="IClock"/> sampled on each frame, or <see langword="null"/> to use the system high-resolution timer.
    /// </param>
    /// <param name="start">Whether the clock starts running immediately.</param>
    public TestSceneClock(IClock? source = null, bool start = true)
        : this(TimeProvider.System, source, start)
    {
    }

    internal TestSceneClock(TimeProvider timeProvider, IClock? source = null, bool start = true)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.timeProvider = timeProvider;
        this.source = source;
        millisecondsPerTick = 1000.0 / timeProvider.TimestampFrequency;
        lastTimestamp = timeProvider.GetTimestamp();
        lastSourceTime = source?.CurrentTime ?? 0;
        isRunning = start;
    }

    /// <inheritdoc />
    public double CurrentTime
    {
        get
        {
            lock (gate)
                return currentTime;
        }
    }

    /// <inheritdoc />
    public double ElapsedFrameTime { get; private set; }

    /// <inheritdoc />
    public double Rate
    {
        get
        {
            lock (gate)
                return rate;
        }
        set
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Clock rate must be a finite non-negative number.");

            lock (gate)
                rate = value;
        }
    }

    /// <inheritdoc />
    public bool IsRunning
    {
        get
        {
            lock (gate)
                return isRunning;
        }
    }

    /// <summary>
    /// Gets or sets the maximum real-time source delta in milliseconds applied per <see cref="ProcessFrame"/> call.
    /// Defaults to <see cref="DEFAULT_MAX_FRAME_DELTA_MS"/>.
    /// </summary>
    public double MaxFrameDeltaMs
    {
        get
        {
            lock (gate)
                return maxFrameDeltaMs;
        }
        set
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "MaxFrameDeltaMs must be a finite non-negative number.");

            lock (gate)
                maxFrameDeltaMs = value;
        }
    }

    /// <summary>
    /// Gets or sets an optional deterministic frame delta in milliseconds used by <see cref="ProcessFrame"/>
    /// instead of sampling real time (scaled by <see cref="Rate"/> while <see cref="IsRunning"/> is <see langword="true"/>).
    /// </summary>
    public double? FixedFrameDeltaMs
    {
        get
        {
            lock (gate)
                return fixedFrameDeltaMs;
        }
        set
        {
            if (value is { } delta && (!double.IsFinite(delta) || delta < 0))
                throw new ArgumentOutOfRangeException(nameof(value), value, "FixedFrameDeltaMs must be a finite non-negative number.");

            lock (gate)
                fixedFrameDeltaMs = value;
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (gate)
        {
            if (isRunning)
                return;

            rebaselineSourceLocked();
            isRunning = true;
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        lock (gate)
            isRunning = false;
    }

    /// <inheritdoc />
    public void Reset()
    {
        lock (gate)
        {
            currentTime = 0;
            ElapsedFrameTime = 0;
            queuedStepDeltaMs = 0;
            isRunning = false;
            rebaselineSourceLocked();
        }
    }

    /// <inheritdoc />
    public bool Seek(double position)
    {
        if (!double.IsFinite(position))
            return false;

        lock (gate)
        {
            currentTime = position;
            ElapsedFrameTime = 0;
            queuedStepDeltaMs = 0;
            rebaselineSourceLocked();
            return true;
        }
    }

    /// <summary>
    /// Immediately advances <see cref="CurrentTime"/> by <paramref name="deltaMs"/> milliseconds
    /// and updates <see cref="ElapsedFrameTime"/>, even when the clock is paused.
    /// </summary>
    /// <param name="deltaMs">The non-negative step duration in milliseconds.</param>
    public void Step(double deltaMs)
    {
        if (!double.IsFinite(deltaMs) || deltaMs < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaMs), deltaMs, "Step duration must be a finite non-negative number.");

        lock (gate)
        {
            ElapsedFrameTime = deltaMs;
            currentTime += deltaMs;
            rebaselineSourceLocked();
        }
    }

    /// <summary>
    /// Queues <paramref name="deltaMs"/> milliseconds to be applied during the next <see cref="ProcessFrame"/> call,
    /// allowing paused browser/test scenes to advance cleanly by one frame on the update thread.
    /// </summary>
    /// <param name="deltaMs">The non-negative step duration in milliseconds.</param>
    public void QueueStep(double deltaMs)
    {
        if (!double.IsFinite(deltaMs) || deltaMs < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaMs), deltaMs, "Queued step duration must be a finite non-negative number.");

        lock (gate)
            queuedStepDeltaMs += deltaMs;
    }

    /// <inheritdoc />
    public void ProcessFrame()
    {
        lock (gate)
        {
            if (queuedStepDeltaMs > 0)
            {
                var stepDelta = queuedStepDeltaMs;
                queuedStepDeltaMs = 0;
                ElapsedFrameTime = stepDelta;
                currentTime += stepDelta;
                rebaselineSourceLocked();
                return;
            }

            if (!isRunning)
            {
                ElapsedFrameTime = 0;
                rebaselineSourceLocked();
                return;
            }

            double delta;

            if (fixedFrameDeltaMs is { } fixedDelta)
            {
                delta = fixedDelta * rate;
            }
            else
            {
                var rawDelta = sampleSourceDeltaLocked();

                if (rawDelta < 0)
                    rawDelta = 0;
                else if (rawDelta > maxFrameDeltaMs)
                    rawDelta = maxFrameDeltaMs;

                delta = rawDelta * rate;
            }

            ElapsedFrameTime = delta;
            currentTime += delta;
        }
    }

    private double sampleSourceDeltaLocked()
    {
        if (source is not null)
        {
            var sourceNow = source.CurrentTime;
            var delta = sourceNow - lastSourceTime;
            lastSourceTime = sourceNow;
            return delta;
        }

        var timestampNow = timeProvider.GetTimestamp();
        var elapsedMs = (timestampNow - lastTimestamp) * millisecondsPerTick;
        lastTimestamp = timestampNow;
        return elapsedMs;
    }

    private void rebaselineSourceLocked()
    {
        if (source is not null)
            lastSourceTime = source.CurrentTime;
        else
            lastTimestamp = timeProvider.GetTimestamp();
    }
}
