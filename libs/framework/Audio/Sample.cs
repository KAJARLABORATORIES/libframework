namespace kajarlabs.Framework.Audio;

/// <summary>
/// A pre-decoded in-memory sound effect asset capable of spawning polyphonic <see cref="SampleChannel"/> instances
/// subject to <see cref="PlaybackConcurrency"/> limits.
/// </summary>
public sealed class Sample : AdjustableAudioComponent, IDisposable
{
    /// <summary>
    /// The default maximum number of simultaneously playing channels permitted for a <see cref="Sample"/>.
    /// </summary>
    public const int DEFAULT_PLAYBACK_CONCURRENCY = 8;

    private readonly AudioManager manager;
    private readonly IAudioBackend backend;
    private readonly bool ownedByStore;
    private readonly Lock stateLock = new();
    private readonly List<SampleChannel> activeChannels = [];

    private AudioSampleHandle handle;
    private int playbackConcurrency = DEFAULT_PLAYBACK_CONCURRENCY;
    private bool disposed;

    internal Sample(
        AudioManager manager,
        IAudioBackend backend,
        AudioBus bus,
        string name,
        AudioSampleHandle handle,
        bool ownedByStore)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        this.manager = manager;
        this.backend = backend;
        this.ownedByStore = ownedByStore;
        this.handle = handle;

        Name = name;
        Bus = bus;

        AttachToParent(bus);
    }

    /// <summary>
    /// Gets the display or resource name of this sample.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the mixer <see cref="AudioBus"/> to which channels spawned by this sample are routed.
    /// </summary>
    public AudioBus Bus { get; }

    /// <summary>
    /// Gets or sets the maximum number of simultaneous active <see cref="SampleChannel"/> instances allowed for this sample.
    /// </summary>
    public int PlaybackConcurrency
    {
        get => Volatile.Read(ref playbackConcurrency);
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            Volatile.Write(ref playbackConcurrency, value);
        }
    }

    /// <summary>
    /// Gets the number of currently tracked active <see cref="SampleChannel"/> instances.
    /// </summary>
    public int ActiveChannelCount
    {
        get
        {
            lock (stateLock)
                return activeChannels.Count;
        }
    }

    /// <summary>
    /// Gets a value indicating whether this sample has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref disposed);

    /// <summary>
    /// Starts playback of a new <see cref="SampleChannel"/> for this sample, or returns <see langword="null"/>
    /// if <see cref="PlaybackConcurrency"/> has been reached or the audio backend is unavailable.
    /// </summary>
    /// <returns>The spawned <see cref="SampleChannel"/>, or <see langword="null"/> if playback could not start.</returns>
    public SampleChannel? Play()
    {
        ReapFinishedChannels();

        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!handle.IsValid || !backend.IsInitialized)
                return null;

            if (activeChannels.Count >= Volatile.Read(ref playbackConcurrency))
                return null;

            var channelHandle = backend.PlaySample(
                handle,
                Bus.Handle,
                (float)Volume.Value,
                (float)Balance.Value,
                (float)Frequency.Value);

            if (!channelHandle.IsValid)
                return null;

            var channel = new SampleChannel(this, backend, channelHandle);
            activeChannels.Add(channel);
            return channel;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (ownedByStore)
            return;

        DisposeInternal(notifyManager: true);
    }

    internal void ReapFinishedChannels()
    {
        lock (stateLock)
        {
            if (disposed || activeChannels.Count == 0)
                return;

            for (var i = activeChannels.Count - 1; i >= 0; i--)
            {
                var channel = activeChannels[i];
                if (!channel.IsPlaying)
                {
                    activeChannels.RemoveAt(i);
                    channel.DisposeInternal(notifySample: false);
                }
            }
        }
    }

    internal void RemoveChannel(SampleChannel channel)
    {
        lock (stateLock)
            activeChannels.Remove(channel);
    }

    internal void DisposeInternal(bool notifyManager)
    {
        AudioSampleHandle handleToDestroy;
        SampleChannel[] channelsToDispose;

        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            handleToDestroy = handle;
            handle = AudioSampleHandle.Invalid;
            channelsToDispose = activeChannels.Count > 0 ? activeChannels.ToArray() : [];
            activeChannels.Clear();
        }

        if (notifyManager)
            manager.UnregisterSample(this);

        for (var i = 0; i < channelsToDispose.Length; i++)
            channelsToDispose[i].DisposeInternal(notifySample: false);

        if (handleToDestroy.IsValid && backend.IsInitialized)
            backend.DestroySample(handleToDestroy);

        DetachAdjustments();
    }
}
