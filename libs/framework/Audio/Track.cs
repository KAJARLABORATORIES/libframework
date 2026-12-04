using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// A playable, seekable audio track implementing <see cref="IAdjustableClock"/> and hierarchical
/// <see cref="AdjustableAudioComponent"/> controls.
/// </summary>
public sealed class Track : AdjustableAudioComponent, IAdjustableClock, IDisposable
{
    private readonly AudioManager manager;
    private readonly IAudioBackend backend;
    private readonly IPcmAudioSource? pcmSource;
    private readonly bool leaveSourceOpen;
    private readonly Lock stateLock = new();

    private AudioTrackHandle handle;
    private AudioTrackCursorState latestCursor;
    private double restartPoint;
    private bool looping;
    private bool hasCompleted;
    private bool disposed;

    internal Track(
        AudioManager manager,
        IAudioBackend backend,
        AudioBus bus,
        string name,
        AudioTrackHandle handle,
        IPcmAudioSource? pcmSource = null,
        bool leaveSourceOpen = false)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        this.manager = manager;
        this.backend = backend;
        this.pcmSource = pcmSource;
        this.leaveSourceOpen = leaveSourceOpen;
        this.handle = handle;

        Name = name;
        Bus = bus;

        AttachToParent(bus);

        if (handle.IsValid && backend.IsInitialized)
        {
            latestCursor = backend.GetTrackCursorState(handle);
            pushLocalAdjustmentsLocked();
        }
    }

    /// <summary>
    /// Occurs when a non-looping track reaches the end of playback.
    /// </summary>
    public event Action? Completed;

    /// <summary>
    /// Gets the display or resource name of this track.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the mixer <see cref="AudioBus"/> to which this track is routed.
    /// </summary>
    public AudioBus Bus { get; }

    /// <summary>
    /// Gets a value indicating whether this track holds a valid loaded backend handle.
    /// </summary>
    public bool IsLoaded
    {
        get
        {
            lock (stateLock)
                return !disposed && handle.IsValid;
        }
    }

    /// <summary>
    /// Gets a value indicating whether this track has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref disposed);

    /// <summary>
    /// Gets the total duration of this track in milliseconds, or <see cref="double.PositiveInfinity"/>
    /// for unbounded live-synthesized streams.
    /// </summary>
    public double Length
    {
        get
        {
            AudioTrackCursorState state;
            lock (stateLock)
                state = latestCursor;

            if (state.LengthInFrames < 0)
                return double.PositiveInfinity;

            return state.SampleRate > 0 ? (state.LengthInFrames * 1000.0) / state.SampleRate : 0.0;
        }
    }

    /// <summary>
    /// Gets the current playback position in milliseconds.
    /// </summary>
    public double CurrentTime
    {
        get
        {
            var state = queryCurrentCursor();
            return state.SampleRate > 0 ? (state.Frame * 1000.0) / state.SampleRate : 0.0;
        }
    }

    /// <summary>
    /// Gets or sets the playback rate multiplier (synchronized with <see cref="AdjustableAudioComponent.Frequency"/>).
    /// </summary>
    public double Rate
    {
        get => Frequency.Value;
        set => Frequency.Value = value;
    }

    /// <summary>
    /// Gets a value indicating whether this track is currently playing.
    /// </summary>
    public bool IsRunning => queryCurrentCursor().IsPlaying;

    /// <summary>
    /// Gets a value indicating whether this track has reached the end of non-looping playback.
    /// </summary>
    public bool HasCompleted => Volatile.Read(ref hasCompleted);

    /// <summary>
    /// Gets or sets a value indicating whether playback automatically loops upon reaching the end.
    /// </summary>
    public bool Looping
    {
        get
        {
            lock (stateLock)
                return looping;
        }
        set
        {
            lock (stateLock)
            {
                if (looping == value)
                    return;

                looping = value;
                updateBackendLoopingLocked();
            }
        }
    }

    /// <summary>
    /// Gets or sets the loop restart position in milliseconds used when <see cref="Looping"/> is <see langword="true"/>.
    /// Defaults to <c>0.0</c>.
    /// </summary>
    public double RestartPoint
    {
        get
        {
            lock (stateLock)
                return restartPoint;
        }
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "RestartPoint must be a finite non-negative number.");

            lock (stateLock)
            {
                if (restartPoint == value)
                    return;

                restartPoint = value;
                updateBackendLoopingLocked();
            }
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!handle.IsValid || !backend.IsInitialized)
                return;

            Volatile.Write(ref hasCompleted, false);
            backend.StartTrack(handle);
            latestCursor = backend.GetTrackCursorState(handle);
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return;

            backend.StopTrack(handle);
            latestCursor = backend.GetTrackCursorState(handle);
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        Stop();
        Seek(0.0);
        Volatile.Write(ref hasCompleted, false);
    }

    /// <inheritdoc />
    public bool Seek(double position)
    {
        if (!double.IsFinite(position) || position < 0.0)
            return false;

        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!handle.IsValid || !backend.IsInitialized)
                return false;

            var sampleRate = latestCursor.SampleRate;
            if (sampleRate <= 0)
            {
                latestCursor = backend.GetTrackCursorState(handle);
                sampleRate = latestCursor.SampleRate;
            }

            if (sampleRate <= 0)
                return false;

            var targetFrame = (long)Math.Round((position / 1000.0) * sampleRate);
            if (!backend.SeekTrackPcm(handle, targetFrame))
                return false;

            latestCursor = backend.GetTrackCursorState(handle);

            if (!latestCursor.AtEnd)
                Volatile.Write(ref hasCompleted, false);

            return true;
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => DisposeInternal(notifyManager: true);

    internal AudioTrackCursorState GetLatestCursorSnapshot()
    {
        lock (stateLock)
            return latestCursor;
    }

    internal void GetSyncState(out double currentTimeMs, out double rate, out bool isRunning)
    {
        AudioTrackCursorState state;

        lock (stateLock)
        {
            if (!disposed && handle.IsValid && backend.IsInitialized)
                latestCursor = backend.GetTrackCursorState(handle);

            state = latestCursor;
        }

        currentTimeMs = state.SampleRate > 0 ? (state.Frame * 1000.0) / state.SampleRate : 0.0;
        rate = Frequency.Value;
        isRunning = state.IsPlaying;
    }

    internal void PollBackendState()
    {
        var raiseCompleted = false;

        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return;

            var wasAtEnd = latestCursor.AtEnd;
            var current = backend.GetTrackCursorState(handle);
            latestCursor = current;

            if (current.AtEnd && !wasAtEnd)
            {
                if (looping && restartPoint > 0.0 && current.SampleRate > 0)
                {
                    var targetFrame = (long)Math.Round((restartPoint / 1000.0) * current.SampleRate);
                    if (backend.SeekTrackPcm(handle, targetFrame))
                    {
                        backend.StartTrack(handle);
                        latestCursor = backend.GetTrackCursorState(handle);
                    }
                }
                else if (!looping)
                {
                    Volatile.Write(ref hasCompleted, true);
                    raiseCompleted = true;
                }
            }
        }

        if (raiseCompleted)
            Completed?.Invoke();
    }

    internal void DisposeInternal(bool notifyManager)
    {
        AudioTrackHandle handleToDestroy;

        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            handleToDestroy = handle;
            handle = AudioTrackHandle.Invalid;
            latestCursor = default;
        }

        if (notifyManager)
            manager.UnregisterTrack(this);

        // Destroy the native track handle BEFORE disposing the IPcmAudioSource so real-time audio callbacks cannot touch a disposed source.
        if (handleToDestroy.IsValid && backend.IsInitialized)
            backend.DestroyTrack(handleToDestroy);

        DetachAdjustments();
        Completed = null;

        if (!leaveSourceOpen)
            pcmSource?.Dispose();
    }

    /// <inheritdoc />
    protected override void OnAdjustmentsChanged()
    {
        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return;

            pushLocalAdjustmentsLocked();
        }
    }

    private AudioTrackCursorState queryCurrentCursor()
    {
        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return latestCursor;

            latestCursor = backend.GetTrackCursorState(handle);
            return latestCursor;
        }
    }

    private void updateBackendLoopingLocked()
    {
        if (disposed || !handle.IsValid || !backend.IsInitialized)
            return;

        // Native looping restarts at frame 0; custom RestartPoint > 0 is handled cleanly on AudioThread in PollBackendState.
        backend.SetTrackLooping(handle, looping && restartPoint <= 0.0);
    }

    private void pushLocalAdjustmentsLocked()
    {
        // Push local track adjustments so native mixer buses do not double-scale ancestor bus values.
        backend.SetTrackVolume(handle, (float)Volume.Value);
        backend.SetTrackPan(handle, (float)Balance.Value);
        backend.SetTrackPitch(handle, (float)Frequency.Value);
    }
}
