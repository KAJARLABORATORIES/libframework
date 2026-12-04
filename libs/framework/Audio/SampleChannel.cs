namespace kajarlabs.Framework.Audio;

/// <summary>
/// A single active playback instance spawned from a <see cref="Audio.Sample"/> with per-instance
/// <see cref="AdjustableAudioComponent.Volume"/>, <see cref="AdjustableAudioComponent.Balance"/>,
/// and <see cref="AdjustableAudioComponent.Frequency"/> controls.
/// </summary>
public sealed class SampleChannel : AdjustableAudioComponent, IDisposable
{
    private readonly IAudioBackend backend;
    private readonly Lock stateLock = new();

    private AudioChannelHandle handle;
    private bool disposed;

    internal SampleChannel(Sample sample, IAudioBackend backend, AudioChannelHandle handle)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(backend);

        Sample = sample;
        this.backend = backend;
        this.handle = handle;

        AttachToParent(sample);
    }

    /// <summary>
    /// Gets the parent <see cref="Audio.Sample"/> that spawned this channel.
    /// </summary>
    public Sample Sample { get; }

    /// <summary>
    /// Gets a value indicating whether this channel is currently playing.
    /// </summary>
    public bool IsPlaying
    {
        get
        {
            lock (stateLock)
                return !disposed && handle.IsValid && backend.IsInitialized && backend.IsChannelPlaying(handle);
        }
    }

    /// <summary>
    /// Gets a value indicating whether this channel has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref disposed);

    /// <summary>
    /// Stops playback of this channel immediately.
    /// </summary>
    public void Stop()
    {
        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return;

            backend.StopChannel(handle);
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => DisposeInternal(notifySample: true);

    internal void DisposeInternal(bool notifySample)
    {
        AudioChannelHandle handleToDestroy;

        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            handleToDestroy = handle;
            handle = AudioChannelHandle.Invalid;
        }

        if (handleToDestroy.IsValid && backend.IsInitialized)
        {
            backend.StopChannel(handleToDestroy);
            backend.DestroyChannel(handleToDestroy);
        }

        DetachAdjustments();

        if (notifySample)
            Sample.RemoveChannel(this);
    }

    /// <inheritdoc />
    protected override void OnAdjustmentsChanged()
    {
        lock (stateLock)
        {
            if (disposed || !handle.IsValid || !backend.IsInitialized)
                return;

            // Sample itself is not a native bus node, so combine Sample and Channel adjustments onto the native voice handle.
            var effectiveVolume = (float)Math.Clamp(Sample.Volume.Value * Volume.Value, 0.0, 1.0);
            var effectiveBalance = (float)Math.Clamp(Sample.Balance.Value + Balance.Value, -1.0, 1.0);
            var effectiveFrequency = (float)Math.Clamp(Sample.Frequency.Value * Frequency.Value, MIN_FREQUENCY, MAX_FREQUENCY);

            backend.SetChannelVolume(handle, effectiveVolume);
            backend.SetChannelPan(handle, effectiveBalance);
            backend.SetChannelPitch(handle, effectiveFrequency);
        }
    }
}
