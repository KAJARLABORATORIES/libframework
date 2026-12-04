using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// A frame-based adjustable clock that provides smooth per-frame interpolated timing synchronized to an
/// audio <see cref="Track"/> (or any <see cref="IAdjustableClock"/>), with deadband filtering, monotonic
/// drift slewing, snap recovery, latency offset compensation, and stall protection.
/// </summary>
public sealed class AudioClock : IAdjustableClock, IFrameBasedClock
{
    /// <summary>
    /// The default drift tolerance in milliseconds below which minor hardware quantization jitter is ignored.
    /// </summary>
    public const double DEFAULT_DRIFT_DEADBAND = 2.0;

    /// <summary>
    /// The default drift threshold in milliseconds above which the clock snaps immediately to the audio source.
    /// </summary>
    public const double DEFAULT_SNAP_THRESHOLD = 50.0;

    /// <summary>
    /// The default maximum fraction of each frame's delta used to smoothly slew drift while preserving monotonic playback.
    /// </summary>
    public const double DEFAULT_DRIFT_CORRECTION_RATE = 0.25;

    /// <summary>
    /// The default duration in milliseconds that a running audio source cursor may remain frozen before the clock
    /// holds its position until hardware playback resumes.
    /// </summary>
    public const double DEFAULT_STALL_THRESHOLD = 150.0;

    private readonly IAdjustableClock referenceClock;

    private double lastRawSourceTime;
    private double lastReferenceTime;
    private double timeSinceSourceChangedMs;
    private double pendingDrift;
    private bool wasSourceRunning;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioClock"/> class synchronized to an optional <see cref="Track"/>.
    /// </summary>
    /// <param name="track">The track to synchronize against, or <see langword="null"/> to run standalone.</param>
    public AudioClock(Track? track = null)
        : this(track, referenceClock: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioClock"/> class synchronized to an optional
    /// <see cref="IAdjustableClock"/> using a custom interpolation reference clock.
    /// </summary>
    /// <param name="source">The authoritative audio clock source, or <see langword="null"/> to run standalone.</param>
    /// <param name="referenceClock">
    /// The high-resolution reference clock used to interpolate between source updates, or <see langword="null"/>
    /// to use a default <see cref="StopwatchClock"/>.
    /// </param>
    public AudioClock(IAdjustableClock? source, IAdjustableClock? referenceClock = null)
    {
        this.referenceClock = referenceClock ?? new StopwatchClock(start: false);
        ChangeSource(source);
    }

    internal AudioClock(IAdjustableClock? source, TimeProvider timeProvider)
        : this(source, new StopwatchClock(timeProvider, start: false))
    {
    }

    /// <summary>
    /// Gets the underlying authoritative audio source clock, or <see langword="null"/> when running standalone.
    /// </summary>
    public IAdjustableClock? Source { get; private set; }

    /// <inheritdoc />
    public double CurrentTime { get; private set; }

    /// <inheritdoc />
    public double ElapsedFrameTime { get; private set; }

    /// <inheritdoc />
    public double Rate
    {
        get => Source?.Rate ?? referenceClock.Rate;
        set
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Clock rate must be a finite number.");

            if (Source is not null)
            {
                Source.Rate = value;
                referenceClock.Rate = Source.Rate;
            }
            else
            {
                referenceClock.Rate = value;
            }
        }
    }

    /// <inheritdoc />
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Gets or sets the latency offset in milliseconds added to the audio source time
    /// (<c>CurrentTime ≈ SourceTime + Offset</c>).
    /// </summary>
    public double Offset
    {
        get;
        set
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Audio clock offset must be a finite number.");

            var delta = value - field;
            if (delta == 0.0)
                return;

            field = value;
            CurrentTime += delta;
            referenceClock.Seek(CurrentTime);
            lastReferenceTime = referenceClock.CurrentTime;
        }
    }

    /// <summary>
    /// Gets the last observed raw time of <see cref="Source"/> in milliseconds before <see cref="Offset"/> is applied.
    /// </summary>
    public double SourceTime { get; private set; }

    /// <summary>
    /// Gets the most recently measured drift in milliseconds between the authoritative audio source
    /// (<c>SourceTime + Offset</c>) and the interpolated frame time.
    /// </summary>
    public double Drift { get; private set; }

    /// <summary>
    /// Gets or sets the drift deadband in milliseconds below which minor jitter is ignored.
    /// </summary>
    public double DriftDeadband
    {
        get;
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DriftDeadband must be a finite non-negative number.");

            if (value > SnapThreshold)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DriftDeadband cannot exceed SnapThreshold.");

            field = value;
        }
    } = DEFAULT_DRIFT_DEADBAND;

    /// <summary>
    /// Gets or sets the drift threshold in milliseconds above which the clock immediately snaps to the source.
    /// </summary>
    public double SnapThreshold
    {
        get;
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "SnapThreshold must be a finite non-negative number.");

            if (value < DriftDeadband)
                throw new ArgumentOutOfRangeException(nameof(value), value, "SnapThreshold cannot be less than DriftDeadband.");

            field = value;
        }
    } = DEFAULT_SNAP_THRESHOLD;

    /// <summary>
    /// Gets or sets the maximum fraction of each frame's delta in <c>(0.0, 1.0]</c> used to smoothly slew drift.
    /// </summary>
    public double DriftCorrectionRate
    {
        get;
        set
        {
            if (!double.IsFinite(value) || value <= 0.0 || value > 1.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DriftCorrectionRate must be in the range (0.0, 1.0].");

            field = value;
        }
    } = DEFAULT_DRIFT_CORRECTION_RATE;

    /// <summary>
    /// Gets or sets the stall timeout in milliseconds after which an unchanged running source cursor pauses
    /// interpolation until hardware updates resume. Set to <c>0.0</c> to disable stall clamping.
    /// </summary>
    public double StallThreshold
    {
        get;
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "StallThreshold must be a finite non-negative number.");

            field = value;
        }
    } = DEFAULT_STALL_THRESHOLD;

    /// <inheritdoc />
    public void Start()
    {
        if (Source is not null)
        {
            Source.Start();
            readSourceState(Source, out var rawSourceTime, out var sourceRate, out var sourceRunning);
            syncReferenceRate(sourceRate);

            var aligned = rawSourceTime + Offset;
            CurrentTime = aligned;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            referenceClock.Seek(aligned);

            if (sourceRunning)
                referenceClock.Start();
            else
                referenceClock.Stop();

            lastReferenceTime = referenceClock.CurrentTime;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = sourceRunning;
            IsRunning = sourceRunning;
            return;
        }

        referenceClock.Start();
        lastReferenceTime = referenceClock.CurrentTime;
        IsRunning = referenceClock.IsRunning;
    }

    /// <inheritdoc />
    public void Stop()
    {
        if (Source is not null)
        {
            Source.Stop();
            readSourceState(Source, out var rawSourceTime, out var sourceRate, out _);
            syncReferenceRate(sourceRate);

            var aligned = rawSourceTime + Offset;
            referenceClock.Stop();
            referenceClock.Seek(aligned);
            lastReferenceTime = referenceClock.CurrentTime;
            CurrentTime = aligned;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = false;
            IsRunning = false;
            return;
        }

        referenceClock.Stop();
        lastReferenceTime = referenceClock.CurrentTime;
        IsRunning = false;
    }

    /// <inheritdoc />
    public void Reset()
    {
        if (Source is not null)
        {
            Source.Reset();
            readSourceState(Source, out var rawSourceTime, out var sourceRate, out _);
            syncReferenceRate(sourceRate);

            var aligned = rawSourceTime + Offset;
            referenceClock.Stop();
            referenceClock.Seek(aligned);
            lastReferenceTime = referenceClock.CurrentTime;
            CurrentTime = aligned;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            ElapsedFrameTime = 0.0;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = false;
            IsRunning = false;
            return;
        }

        referenceClock.Reset();
        referenceClock.Seek(Offset);
        lastReferenceTime = referenceClock.CurrentTime;
        CurrentTime = Offset;
        SourceTime = 0.0;
        lastRawSourceTime = 0.0;
        ElapsedFrameTime = 0.0;
        timeSinceSourceChangedMs = 0.0;
        pendingDrift = 0.0;
        Drift = 0.0;
        wasSourceRunning = false;
        IsRunning = false;
    }

    /// <inheritdoc />
    public bool Seek(double position)
    {
        if (!double.IsFinite(position))
            return false;

        if (Source is not null)
        {
            if (!Source.Seek(position - Offset))
                return false;

            readSourceState(Source, out var rawSourceTime, out var sourceRate, out var sourceRunning);
            syncReferenceRate(sourceRate);

            var aligned = rawSourceTime + Offset;
            CurrentTime = aligned;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            referenceClock.Seek(aligned);

            if (sourceRunning)
                referenceClock.Start();
            else
                referenceClock.Stop();

            lastReferenceTime = referenceClock.CurrentTime;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = sourceRunning;
            IsRunning = sourceRunning;
            return true;
        }

        if (!referenceClock.Seek(position))
            return false;

        CurrentTime = referenceClock.CurrentTime;
        lastReferenceTime = CurrentTime;
        SourceTime = CurrentTime - Offset;
        lastRawSourceTime = SourceTime;
        pendingDrift = 0.0;
        Drift = 0.0;
        return true;
    }

    /// <summary>
    /// Switches the authoritative audio source and aligns the clock snapshot to the new source's state.
    /// </summary>
    /// <param name="newSource">The new audio clock source, or <see langword="null"/> to run standalone.</param>
    public void ChangeSource(IAdjustableClock? newSource)
    {
        Source = newSource;

        if (newSource is not null)
        {
            readSourceState(newSource, out var rawSourceTime, out var sourceRate, out var sourceRunning);
            syncReferenceRate(sourceRate);

            var aligned = rawSourceTime + Offset;
            CurrentTime = aligned;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            referenceClock.Seek(aligned);

            if (sourceRunning)
                referenceClock.Start();
            else
                referenceClock.Stop();

            lastReferenceTime = referenceClock.CurrentTime;
            ElapsedFrameTime = 0.0;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = sourceRunning;
            IsRunning = sourceRunning;
            return;
        }

        lastReferenceTime = referenceClock.CurrentTime;
        CurrentTime = lastReferenceTime;
        SourceTime = CurrentTime - Offset;
        lastRawSourceTime = SourceTime;
        ElapsedFrameTime = 0.0;
        timeSinceSourceChangedMs = 0.0;
        pendingDrift = 0.0;
        Drift = 0.0;
        wasSourceRunning = false;
        IsRunning = referenceClock.IsRunning;
    }

    /// <inheritdoc />
    public void ProcessFrame()
    {
        var previousTime = CurrentTime;

        if (Source is null)
        {
            processStandaloneFrame(previousTime);
            return;
        }

        readSourceState(Source, out var rawSourceTime, out var sourceRate, out var sourceRunning);
        syncReferenceRate(sourceRate);

        var effectiveSourceTime = rawSourceTime + Offset;

        if (sourceRunning && !wasSourceRunning)
        {
            referenceClock.Seek(effectiveSourceTime);
            referenceClock.Start();
            lastReferenceTime = referenceClock.CurrentTime;
            CurrentTime = effectiveSourceTime;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = true;
            IsRunning = true;
            ElapsedFrameTime = CurrentTime - previousTime;
            return;
        }

        if (!sourceRunning && wasSourceRunning)
        {
            referenceClock.Stop();
            referenceClock.Seek(effectiveSourceTime);
            lastReferenceTime = referenceClock.CurrentTime;
            CurrentTime = effectiveSourceTime;
            SourceTime = rawSourceTime;
            lastRawSourceTime = rawSourceTime;
            timeSinceSourceChangedMs = 0.0;
            pendingDrift = 0.0;
            Drift = 0.0;
            wasSourceRunning = false;
            IsRunning = false;
            ElapsedFrameTime = CurrentTime - previousTime;
            return;
        }

        if (!sourceRunning)
        {
            if (rawSourceTime != lastRawSourceTime)
            {
                CurrentTime = effectiveSourceTime;
                referenceClock.Seek(effectiveSourceTime);
                lastReferenceTime = referenceClock.CurrentTime;
                lastRawSourceTime = rawSourceTime;
            }

            SourceTime = rawSourceTime;
            Drift = 0.0;
            pendingDrift = 0.0;
            IsRunning = false;
            ElapsedFrameTime = CurrentTime - previousTime;
            return;
        }

        var refNow = referenceClock.CurrentTime;
        var refDelta = refNow - lastReferenceTime;
        lastReferenceTime = refNow;

        var sourceChanged = rawSourceTime != lastRawSourceTime;

        if (sourceChanged)
        {
            var isBackwardWrap = (sourceRate > 0.0 && rawSourceTime < lastRawSourceTime)
                                 || (sourceRate < 0.0 && rawSourceTime > lastRawSourceTime);
            var predictedTime = CurrentTime + refDelta;
            var drift = effectiveSourceTime - predictedTime;

            lastRawSourceTime = rawSourceTime;
            SourceTime = rawSourceTime;
            timeSinceSourceChangedMs = 0.0;
            Drift = drift;

            if (isBackwardWrap || Math.Abs(drift) > SnapThreshold)
            {
                CurrentTime = effectiveSourceTime;
                referenceClock.Seek(effectiveSourceTime);
                lastReferenceTime = referenceClock.CurrentTime;
                pendingDrift = 0.0;
                ElapsedFrameTime = CurrentTime - previousTime;
                return;
            }

            pendingDrift = Math.Abs(drift) <= DriftDeadband ? 0.0 : drift;
        }
        else
        {
            var unscaledDelta = Math.Abs(sourceRate) > 0.0
                ? Math.Abs(refDelta / sourceRate)
                : Math.Abs(refDelta);

            timeSinceSourceChangedMs += unscaledDelta;

            if (StallThreshold > 0.0 && timeSinceSourceChangedMs >= StallThreshold)
            {
                ElapsedFrameTime = 0.0;
                return;
            }
        }

        var step = refDelta;

        if (pendingDrift != 0.0)
        {
            var maxCorrection = Math.Abs(refDelta) * DriftCorrectionRate;
            var correction = Math.Clamp(pendingDrift, -maxCorrection, maxCorrection);
            step += correction;
            pendingDrift -= correction;

            if (Math.Abs(pendingDrift) < 1e-6)
                pendingDrift = 0.0;
        }

        CurrentTime += step;
        ElapsedFrameTime = CurrentTime - previousTime;
    }

    private void processStandaloneFrame(double previousTime)
    {
        var refNow = referenceClock.CurrentTime;
        var running = referenceClock.IsRunning;

        if (running)
            CurrentTime += refNow - lastReferenceTime;

        lastReferenceTime = refNow;
        SourceTime = CurrentTime - Offset;
        lastRawSourceTime = SourceTime;
        Drift = 0.0;
        pendingDrift = 0.0;
        IsRunning = running;
        ElapsedFrameTime = CurrentTime - previousTime;
    }

    private void syncReferenceRate(double targetRate)
    {
        if (referenceClock.Rate != targetRate)
            referenceClock.Rate = targetRate;
    }

    private static void readSourceState(
        IAdjustableClock clockSource,
        out double currentTimeMs,
        out double rate,
        out bool isRunning)
    {
        if (clockSource is Track track)
        {
            track.GetSyncState(out currentTimeMs, out rate, out isRunning);
            return;
        }

        currentTimeMs = clockSource.CurrentTime;
        rate = clockSource.Rate;
        isRunning = clockSource.IsRunning;
    }
}
