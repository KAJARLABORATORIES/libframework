using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// Coordinates audio backend lifecycle, control-plane updates on the <see cref="AudioThread"/>,
/// and device state for a <see cref="Platform.GameHost"/>.
/// </summary>
public sealed partial class AudioManager : IDisposable
{
    private readonly Lock lifecycleLock = new();
    private readonly Lock registryLock = new();
    private readonly IAudioBackend? preferredBackend;
    private readonly NullAudioBackend nullBackend = new();
    private readonly ILogger logger;
    private readonly List<Track> activeTracks = [];
    private readonly List<Sample> activeSamples = [];
    private readonly List<Track> pollTracksBuffer = [];
    private readonly List<Sample> pollSamplesBuffer = [];

    private IAudioBackend activeBackend;
    private AudioDeviceInfo deviceInfo;
    private bool isInitialized;
    private bool isUsingNullBackend = true;
    private bool disposed;

    internal AudioManager(AudioThread audioThread, IAudioBackend? preferredBackend = null, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(audioThread);

        Thread = audioThread;
        this.preferredBackend = preferredBackend;
        this.logger = logger ?? NullLogger.Instance;
        activeBackend = nullBackend;
        deviceInfo = nullBackend.GetDeviceInfo();
    }

    /// <summary>
    /// Gets the dedicated <see cref="AudioThread"/> driving audio control-plane updates.
    /// </summary>
    public AudioThread Thread { get; }

    /// <summary>
    /// Gets the hierarchical <see cref="AudioMixer"/> managing <see cref="AudioMixer.Master"/>,
    /// <see cref="AudioMixer.Tracks"/>, <see cref="AudioMixer.Samples"/>, and custom buses.
    /// </summary>
    public AudioMixer Mixer { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the active audio backend is currently initialized.
    /// </summary>
    public bool IsInitialized => Volatile.Read(ref isInitialized);

    /// <summary>
    /// Gets a value indicating whether audio playback is currently routed to the silent headless null backend.
    /// </summary>
    public bool IsUsingNullBackend => Volatile.Read(ref isUsingNullBackend);

    /// <summary>
    /// Gets the output sample rate in Hz reported by the active audio device.
    /// </summary>
    public int DeviceSampleRate
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.SampleRate;
        }
    }

    /// <summary>
    /// Gets the output channel count reported by the active audio device.
    /// </summary>
    public int DeviceChannels
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.Channels;
        }
    }

    /// <summary>
    /// Gets the nominal device period size in PCM frames reported by the active audio device.
    /// </summary>
    public int DevicePeriodFrames
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.PeriodFrames;
        }
    }

    /// <summary>
    /// Gets the number of active tracks currently registered with this manager.
    /// </summary>
    public int ActiveTrackCount
    {
        get
        {
            lock (registryLock)
                return activeTracks.Count;
        }
    }

    /// <summary>
    /// Gets the number of active samples currently registered with this manager.
    /// </summary>
    public int ActiveSampleCount
    {
        get
        {
            lock (registryLock)
                return activeSamples.Count;
        }
    }

    internal IAudioBackend ActiveBackend => Volatile.Read(ref activeBackend);

    /// <summary>
    /// Creates a new playable <see cref="Track"/> backed by a pull-based <see cref="IPcmAudioSource"/>
    /// routed into <paramref name="bus"/> (or <see cref="AudioMixer.Tracks"/> when <see langword="null"/>).
    /// </summary>
    /// <param name="source">The PCM audio source providing interleaved float32 frames.</param>
    /// <param name="name">An optional display name for the track.</param>
    /// <param name="bus">The target mixer bus, or <see langword="null"/> to use <see cref="AudioMixer.Tracks"/>.</param>
    /// <param name="leaveOpen">
    /// Whether to leave <paramref name="source"/> undisposed when the returned <see cref="Track"/> is disposed.
    /// </param>
    /// <returns>The created <see cref="Track"/>.</returns>
    public Track CreateTrack(IPcmAudioSource source, string? name = null, AudioBus? bus = null, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);

        var targetBus = resolveBus(bus, Mixer.Tracks);
        var backend = ActiveBackend;

        if (!Volatile.Read(ref isInitialized) || !backend.IsInitialized)
            throw new InvalidOperationException("Cannot create audio tracks before AudioManager is initialized.");

        var handle = backend.CreateTrackFromPcmSource(targetBus.Handle, source);
        if (!handle.IsValid)
            throw new InvalidOperationException("Failed to create audio track from PCM source.");

        var track = new Track(
            this,
            backend,
            targetBus,
            string.IsNullOrWhiteSpace(name) ? "pcm-source" : name,
            handle,
            source,
            leaveOpen);

        registerTrack(track);
        return track;
    }

    /// <summary>
    /// Creates a <see cref="TrackStore"/> backed by <paramref name="resources"/> and routed to
    /// <paramref name="bus"/> (or <see cref="AudioMixer.Tracks"/> when <see langword="null"/>).
    /// </summary>
    public TrackStore GetTrackStore(IResourceProvider resources, AudioBus? bus = null)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);

        var resolvedBus = bus is not null ? resolveBus(bus, Mixer.Tracks) : null;
        return new TrackStore(this, resources, resolvedBus);
    }

    /// <summary>
    /// Creates a <see cref="SampleStore"/> backed by <paramref name="resources"/> and routed to
    /// <paramref name="bus"/> (or <see cref="AudioMixer.Samples"/> when <see langword="null"/>).
    /// </summary>
    public SampleStore GetSampleStore(IResourceProvider resources, AudioBus? bus = null)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);

        var resolvedBus = bus is not null ? resolveBus(bus, Mixer.Samples) : null;
        return new SampleStore(this, resources, resolvedBus);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IAudioBackend? backendToDispose;

        lock (lifecycleLock)
        {
            if (disposed)
                return;

            disposed = true;
            shutdownLocked();
            backendToDispose = preferredBackend;
        }

        Mixer.Dispose();

        try
        {
            backendToDispose?.Dispose();
        }
        finally
        {
            nullBackend.Dispose();
        }
    }

    internal void Initialize(bool enableHardwareAudio)
    {
        lock (lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (isInitialized)
                return;

            IAudioBackend selected = nullBackend;
            var usingNull = true;

            if (enableHardwareAudio && preferredBackend is not null)
            {
                try
                {
                    if (preferredBackend.Initialize())
                    {
                        selected = preferredBackend;
                        usingNull = false;
                    }
                    else
                    {
                        logBackendInitReturnedFalse(logger);
                    }
                }
                catch (Exception ex)
                {
                    logBackendInitFailed(logger, ex);
                }
            }

            if (usingNull)
            {
                nullBackend.Initialize();
                selected = nullBackend;
            }

            Volatile.Write(ref activeBackend, selected);
            deviceInfo = selected.GetDeviceInfo();
            Volatile.Write(ref isUsingNullBackend, usingNull);
            Volatile.Write(ref isInitialized, true);
            Mixer.AttachBackend(selected);

            if (usingNull)
                logNullAudioInitialized(logger, deviceInfo.SampleRate, deviceInfo.Channels);
            else
                logAudioInitialized(logger, deviceInfo.SampleRate, deviceInfo.Channels, deviceInfo.PeriodFrames);
        }
    }

    internal void Update(double elapsedMilliseconds)
    {
        if (!Volatile.Read(ref isInitialized))
            return;

        Volatile.Read(ref activeBackend).Update(elapsedMilliseconds);

        pollTracksBuffer.Clear();
        pollSamplesBuffer.Clear();

        lock (registryLock)
        {
            for (var i = 0; i < activeTracks.Count; i++)
                pollTracksBuffer.Add(activeTracks[i]);

            for (var i = 0; i < activeSamples.Count; i++)
                pollSamplesBuffer.Add(activeSamples[i]);
        }

        for (var i = 0; i < pollTracksBuffer.Count; i++)
            pollTracksBuffer[i].PollBackendState();

        for (var i = 0; i < pollSamplesBuffer.Count; i++)
            pollSamplesBuffer[i].ReapFinishedChannels();

        pollTracksBuffer.Clear();
        pollSamplesBuffer.Clear();
    }

    internal void Shutdown()
    {
        lock (lifecycleLock)
            shutdownLocked();
    }

    internal Track? CreateTrackFromMemory(string name, ReadOnlySpan<byte> encodedData, AudioBus? bus = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);

        if (encodedData.IsEmpty)
            return null;

        var targetBus = resolveBus(bus, Mixer.Tracks);
        var backend = ActiveBackend;

        if (!Volatile.Read(ref isInitialized) || !backend.IsInitialized)
            return null;

        var handle = backend.CreateTrackFromMemory(targetBus.Handle, encodedData);
        if (!handle.IsValid)
            return null;

        var track = new Track(this, backend, targetBus, name, handle);
        registerTrack(track);
        return track;
    }

    internal Sample? CreateSampleFromMemory(string name, ReadOnlySpan<byte> encodedData, AudioBus? bus = null, bool ownedByStore = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed), this);

        if (encodedData.IsEmpty)
            return null;

        var targetBus = resolveBus(bus, Mixer.Samples);
        var backend = ActiveBackend;

        if (!Volatile.Read(ref isInitialized) || !backend.IsInitialized)
            return null;

        var handle = backend.CreateSampleFromMemory(encodedData);
        if (!handle.IsValid)
            return null;

        var sample = new Sample(this, backend, targetBus, name, handle, ownedByStore);
        registerSample(sample);
        return sample;
    }

    internal void UnregisterTrack(Track track)
    {
        lock (registryLock)
            activeTracks.Remove(track);
    }

    internal void UnregisterSample(Sample sample)
    {
        lock (registryLock)
            activeSamples.Remove(sample);
    }

    private void registerTrack(Track track)
    {
        lock (registryLock)
            activeTracks.Add(track);
    }

    private void registerSample(Sample sample)
    {
        lock (registryLock)
            activeSamples.Add(sample);
    }

    private AudioBus resolveBus(AudioBus? bus, AudioBus fallback)
    {
        var resolved = bus ?? fallback;
        if (!ReferenceEquals(resolved.Owner, Mixer))
            throw new ArgumentException("AudioBus must belong to this AudioManager's AudioMixer.", nameof(bus));

        ObjectDisposedException.ThrowIf(resolved.IsDisposed, resolved);
        return resolved;
    }

    private void shutdownLocked()
    {
        if (!isInitialized)
            return;

        disposeActivePlaybackResources();
        Mixer.DetachBackend(destroyHandles: true);

        var current = activeBackend;

        try
        {
            current.Shutdown();
        }
        catch (Exception ex)
        {
            logBackendShutdownFailed(logger, ex);
        }
        finally
        {
            Volatile.Write(ref activeBackend, nullBackend);
            deviceInfo = nullBackend.GetDeviceInfo();
            Volatile.Write(ref isUsingNullBackend, true);
            Volatile.Write(ref isInitialized, false);
        }
    }

    private void disposeActivePlaybackResources()
    {
        Track[] tracksSnapshot;
        Sample[] samplesSnapshot;

        lock (registryLock)
        {
            tracksSnapshot = activeTracks.Count > 0 ? activeTracks.ToArray() : [];
            samplesSnapshot = activeSamples.Count > 0 ? activeSamples.ToArray() : [];
            activeTracks.Clear();
            activeSamples.Clear();
        }

        for (var i = 0; i < tracksSnapshot.Length; i++)
            tracksSnapshot[i].DisposeInternal(notifyManager: false);

        for (var i = 0; i < samplesSnapshot.Length; i++)
            samplesSnapshot[i].DisposeInternal(notifyManager: false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio initialized ({SampleRate} Hz, {Channels} ch, period {PeriodFrames} frames)")]
    private static partial void logAudioInitialized(ILogger logger, int sampleRate, int channels, int periodFrames);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Audio initialized using NullAudioBackend ({SampleRate} Hz, {Channels} ch)")]
    private static partial void logNullAudioInitialized(ILogger logger, int sampleRate, int channels);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio backend initialization returned false; falling back to NullAudioBackend")]
    private static partial void logBackendInitReturnedFalse(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio backend initialization failed; falling back to NullAudioBackend")]
    private static partial void logBackendInitFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error shutting down audio backend")]
    private static partial void logBackendShutdownFailed(ILogger logger, Exception exception);
}
