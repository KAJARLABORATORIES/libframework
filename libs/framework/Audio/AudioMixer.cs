namespace kajarlabs.Framework.Audio;

/// <summary>
/// Manages the hierarchical tree of <see cref="AudioBus"/> routing groups for an <see cref="AudioManager"/>.
/// </summary>
public sealed class AudioMixer : IDisposable
{
    private readonly Lock mixerLock = new();
    private readonly List<AudioBus> buses = [];

    private IAudioBackend? activeBackend;
    private bool disposed;

    internal AudioMixer()
    {
        Master = new AudioBus(this, "Master", parent: null, isBuiltIn: true);
        Tracks = new AudioBus(this, "Tracks", parent: Master, isBuiltIn: true);
        Samples = new AudioBus(this, "Samples", parent: Master, isBuiltIn: true);

        buses.Add(Master);
        buses.Add(Tracks);
        buses.Add(Samples);
    }

    /// <summary>
    /// Gets the root master mixer bus.
    /// </summary>
    public AudioBus Master { get; }

    /// <summary>
    /// Gets the default mixer bus for music and streamed <see cref="Track"/> playback (child of <see cref="Master"/>).
    /// </summary>
    public AudioBus Tracks { get; }

    /// <summary>
    /// Gets the default mixer bus for sound effect <see cref="Sample"/> playback (child of <see cref="Master"/>).
    /// </summary>
    public AudioBus Samples { get; }

    /// <summary>
    /// Creates a new custom child <see cref="AudioBus"/> routed into <paramref name="parent"/>
    /// (or <see cref="Master"/> when <paramref name="parent"/> is <see langword="null"/>).
    /// </summary>
    /// <param name="name">The non-empty display name of the bus.</param>
    /// <param name="parent">The optional parent bus belonging to this mixer.</param>
    /// <returns>The created <see cref="AudioBus"/>.</returns>
    public AudioBus CreateBus(string name, AudioBus? parent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        AudioBus created;
        IAudioBackend? backend;

        lock (mixerLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            var resolvedParent = parent ?? Master;
            if (!ReferenceEquals(resolvedParent.Owner, this))
                throw new ArgumentException("Parent bus must belong to the same AudioMixer.", nameof(parent));

            ObjectDisposedException.ThrowIf(resolvedParent.IsDisposed, resolvedParent);

            created = new AudioBus(this, name, resolvedParent, isBuiltIn: false);
            buses.Add(created);
            backend = activeBackend;
        }

        if (backend is not null && backend.IsInitialized)
            created.AttachBackend(backend);

        return created;
    }

    /// <summary>
    /// Copies all active mixer buses (built-in and custom) into <paramref name="destination"/>, ordered parents before children.
    /// </summary>
    /// <param name="destination">The list to populate with active <see cref="AudioBus"/> instances.</param>
    public void CopyBuses(List<AudioBus> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);

        lock (mixerLock)
        {
            for (var i = 0; i < buses.Count; i++)
                destination.Add(buses[i]);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        AudioBus[] snapshot;

        lock (mixerLock)
        {
            if (disposed)
                return;

            disposed = true;
            activeBackend = null;
            snapshot = buses.ToArray();
            buses.Clear();
        }

        // Dispose children before parents.
        for (var i = snapshot.Length - 1; i >= 0; i--)
            snapshot[i].DisposeInternal(notifyOwner: false);
    }

    internal void AttachBackend(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);

        lock (mixerLock)
        {
            if (disposed)
                return;

            activeBackend = backend;

            // Buses are ordered parents before children.
            for (var i = 0; i < buses.Count; i++)
                buses[i].AttachBackend(backend);
        }
    }

    internal void DetachBackend(bool destroyHandles)
    {
        lock (mixerLock)
        {
            activeBackend = null;

            for (var i = buses.Count - 1; i >= 0; i--)
                buses[i].DetachBackend(destroyHandles);
        }
    }

    internal void RemoveBus(AudioBus bus)
    {
        lock (mixerLock)
            buses.Remove(bus);
    }
}
