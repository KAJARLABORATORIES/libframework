namespace kajarlabs.Framework.Audio;

/// <summary>
/// A mixer routing bus grouping tracks, samples, or child buses under shared <see cref="AdjustableAudioComponent.Volume"/>,
/// <see cref="AdjustableAudioComponent.Balance"/>, and <see cref="AdjustableAudioComponent.Frequency"/> controls.
/// </summary>
public sealed class AudioBus : AdjustableAudioComponent, IDisposable
{
    private readonly bool isBuiltIn;
    private readonly Lock stateLock = new();

    private IAudioBackend? attachedBackend;
    private AudioBusHandle handle;
    private bool disposed;

    internal AudioBus(AudioMixer owner, string name, AudioBus? parent, bool isBuiltIn)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Owner = owner;
        this.isBuiltIn = isBuiltIn;
        Name = name;
        Parent = parent;

        if (parent is not null)
            AttachToParent(parent);
    }

    /// <summary>
    /// Gets the display name of this mixer bus.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the parent mixer bus, or <see langword="null"/> for the root <see cref="AudioMixer.Master"/> bus.
    /// </summary>
    public AudioBus? Parent { get; }

    /// <summary>
    /// Gets a value indicating whether this bus has been disposed.
    /// </summary>
    public bool IsDisposed => Volatile.Read(ref disposed);

    internal AudioMixer Owner { get; }

    internal AudioBusHandle Handle
    {
        get
        {
            lock (stateLock)
                return handle;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (isBuiltIn)
            return;

        DisposeInternal(notifyOwner: true);
    }

    internal void DisposeInternal(bool notifyOwner)
    {
        IAudioBackend? backendToRelease;
        AudioBusHandle handleToDestroy;

        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            backendToRelease = attachedBackend;
            handleToDestroy = handle;
            attachedBackend = null;
            handle = AudioBusHandle.Invalid;
        }

        if (backendToRelease is not null && handleToDestroy.IsValid && backendToRelease.IsInitialized)
            backendToRelease.DestroyBus(handleToDestroy);

        DetachAdjustments();

        if (notifyOwner)
            Owner.RemoveBus(this);
    }

    internal void AttachBackend(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);

        lock (stateLock)
        {
            if (disposed)
                return;

            var parentHandle = Parent?.Handle ?? AudioBusHandle.Invalid;
            var created = backend.CreateBus(parentHandle);

            attachedBackend = backend;
            handle = created;

            if (created.IsValid)
                pushLocalAdjustmentsLocked(backend, created);
        }
    }

    internal void DetachBackend(bool destroyHandle)
    {
        IAudioBackend? backendToRelease;
        AudioBusHandle handleToDestroy;

        lock (stateLock)
        {
            backendToRelease = attachedBackend;
            handleToDestroy = handle;
            attachedBackend = null;
            handle = AudioBusHandle.Invalid;
        }

        if (destroyHandle && backendToRelease is not null && handleToDestroy.IsValid && backendToRelease.IsInitialized)
            backendToRelease.DestroyBus(handleToDestroy);
    }

    /// <inheritdoc />
    protected override void OnAdjustmentsChanged()
    {
        lock (stateLock)
        {
            if (disposed || attachedBackend is null || !handle.IsValid || !attachedBackend.IsInitialized)
                return;

            pushLocalAdjustmentsLocked(attachedBackend, handle);
        }
    }

    private void pushLocalAdjustmentsLocked(IAudioBackend backend, AudioBusHandle busHandle)
    {
        // Push local bus parameters so native mixer buses (e.g., ma_sound_group) do not double-scale ancestor adjustments.
        backend.SetBusVolume(busHandle, (float)Volume.Value);
        backend.SetBusPan(busHandle, (float)Balance.Value);
        backend.SetBusPitch(busHandle, (float)Frequency.Value);
    }
}
