using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Audio;

internal sealed unsafe class MiniaudioBackend : IAudioBackend
{
    private readonly Lock stateLock = new();
    private readonly Lock bridgeLock = new();
    private readonly Dictionary<nint, PcmSourceBridge> pcmBridges = [];
    private readonly bool noDevice;
    private readonly uint requestedSampleRate;
    private readonly uint requestedChannels;
    private readonly uint requestedPeriodFrames;

    private nint engine;
    private AudioDeviceInfo deviceInfo;
    private bool disposed;

    public MiniaudioBackend()
        : this(noDevice: false)
    {
    }

    internal MiniaudioBackend(bool noDevice, uint sampleRate = 0, uint channels = 0, uint periodFrames = 0)
    {
        this.noDevice = noDevice;
        requestedSampleRate = sampleRate;
        requestedChannels = channels;
        requestedPeriodFrames = periodFrames;
    }

    public bool IsInitialized => Volatile.Read(ref engine) != 0;

    public bool Initialize()
    {
        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (engine != 0)
                return true;

            var abiVersion = KlAudioNative.AbiVersion();
            if (abiVersion != KlAudioNative.EXPECTED_ABI_VERSION)
            {
                throw new InvalidOperationException(
                    $"Incompatible kl_audio native ABI version {abiVersion}; expected {KlAudioNative.EXPECTED_ABI_VERSION}.");
            }

            var result = KlAudioNative.EngineCreate(
                requestedSampleRate,
                requestedChannels,
                requestedPeriodFrames,
                noDevice ? 1 : 0,
                out var createdEngine);

            if (result != KlAudioResult.Ok || createdEngine == 0)
                return false;

            if (KlAudioNative.EngineGetInfo(createdEngine, out var sr, out var ch, out var pf) == KlAudioResult.Ok)
            {
                deviceInfo = new AudioDeviceInfo((int)sr, (int)ch, (int)pf);
            }
            else
            {
                deviceInfo = new AudioDeviceInfo(
                    NullAudioBackend.DEFAULT_SAMPLE_RATE,
                    NullAudioBackend.DEFAULT_CHANNELS,
                    NullAudioBackend.DEFAULT_PERIOD_FRAMES);
            }

            Volatile.Write(ref engine, createdEngine);
            return true;
        }
    }

    public void Shutdown()
    {
        nint engineToDestroy;

        lock (stateLock)
        {
            engineToDestroy = Volatile.Read(ref engine);
            if (engineToDestroy == 0)
                return;

            Volatile.Write(ref engine, 0);
            deviceInfo = default;
        }

        KlAudioNative.EngineDestroy(engineToDestroy);
        freeAllPcmBridges();
    }

    public void Update(double elapsedMilliseconds)
    {
        // Real-time mixing runs on miniaudio's native OS audio thread (or via ReadPcmFrames in no_device tests).
    }

    public AudioDeviceInfo GetDeviceInfo()
    {
        lock (stateLock)
            return deviceInfo;
    }

    public AudioBusHandle CreateBus(AudioBusHandle parentBus)
    {
        var currentEngine = Volatile.Read(ref engine);
        if (currentEngine == 0)
            return AudioBusHandle.Invalid;

        var result = KlAudioNative.BusCreate(currentEngine, parentBus.Value, out var createdBus);
        return result == KlAudioResult.Ok && createdBus != 0
            ? new AudioBusHandle(createdBus)
            : AudioBusHandle.Invalid;
    }

    public void DestroyBus(AudioBusHandle bus)
    {
        if (!bus.IsValid)
            return;

        KlAudioNative.BusDestroy(bus.Value);
    }

    public void SetBusVolume(AudioBusHandle bus, float volume)
    {
        if (!bus.IsValid)
            return;

        _ = KlAudioNative.BusSetVolume(bus.Value, sanitizeVolume(volume));
    }

    public void SetBusPan(AudioBusHandle bus, float pan)
    {
        if (!bus.IsValid)
            return;

        _ = KlAudioNative.BusSetPan(bus.Value, sanitizePan(pan));
    }

    public void SetBusPitch(AudioBusHandle bus, float pitch)
    {
        if (!bus.IsValid)
            return;

        _ = KlAudioNative.BusSetPitch(bus.Value, sanitizePitch(pitch));
    }

    public AudioTrackHandle CreateTrackFromMemory(AudioBusHandle bus, ReadOnlySpan<byte> encodedData)
    {
        var currentEngine = Volatile.Read(ref engine);
        if (currentEngine == 0 || encodedData.IsEmpty)
            return AudioTrackHandle.Invalid;

        fixed (byte* dataPtr = encodedData)
        {
            var result = KlAudioNative.TrackCreateFromMemory(
                currentEngine,
                bus.Value,
                dataPtr,
                (nuint)encodedData.Length,
                out var createdTrack);

            return result == KlAudioResult.Ok && createdTrack != 0
                ? new AudioTrackHandle(createdTrack)
                : AudioTrackHandle.Invalid;
        }
    }

    public AudioTrackHandle CreateTrackFromPcmSource(AudioBusHandle bus, IPcmAudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var currentEngine = Volatile.Read(ref engine);
        if (currentEngine == 0 || source.SampleRate <= 0 || source.ChannelCount <= 0 || source.LengthInFrames < -1)
            return AudioTrackHandle.Invalid;

        var bridge = new PcmSourceBridge(source);
        var gcHandle = GCHandle.Alloc(bridge);
        bridge.AttachHandle(gcHandle);

        delegate* unmanaged[Cdecl]<nint, float*, ulong, ulong> readCallback = &onPcmRead;
        delegate* unmanaged[Cdecl]<nint, long, int> seekCallback = source.CanSeek ? &onPcmSeek : null;

        var result = KlAudioNative.TrackCreateFromPcmSource(
            currentEngine,
            bus.Value,
            (uint)source.SampleRate,
            (uint)source.ChannelCount,
            source.LengthInFrames,
            readCallback,
            seekCallback,
            GCHandle.ToIntPtr(gcHandle),
            out var createdTrack);

        if (result != KlAudioResult.Ok || createdTrack == 0)
        {
            bridge.FreeHandle();
            return AudioTrackHandle.Invalid;
        }

        lock (bridgeLock)
            pcmBridges[createdTrack] = bridge;

        return new AudioTrackHandle(createdTrack);
    }

    public void DestroyTrack(AudioTrackHandle track)
    {
        if (!track.IsValid)
            return;

        // Destroy synchronously in native code BEFORE freeing the GCHandle so callbacks can never fire after free.
        KlAudioNative.TrackDestroy(track.Value);

        PcmSourceBridge? bridge;
        lock (bridgeLock)
            pcmBridges.Remove(track.Value, out bridge);

        bridge?.FreeHandle();
    }

    public void StartTrack(AudioTrackHandle track)
    {
        if (!track.IsValid)
            return;

        if (KlAudioNative.TrackGetCursorState(track.Value, out _, out _, out _, out _, out var atEnd) == KlAudioResult.Ok
            && atEnd != 0)
        {
            _ = KlAudioNative.TrackSeekPcm(track.Value, 0);
        }

        _ = KlAudioNative.TrackStart(track.Value);
    }

    public void StopTrack(AudioTrackHandle track)
    {
        if (!track.IsValid)
            return;

        _ = KlAudioNative.TrackStop(track.Value);
    }

    public bool SeekTrackPcm(AudioTrackHandle track, long frameIndex)
    {
        if (!track.IsValid || frameIndex < 0)
            return false;

        return KlAudioNative.TrackSeekPcm(track.Value, (ulong)frameIndex) == KlAudioResult.Ok;
    }

    public AudioTrackCursorState GetTrackCursorState(AudioTrackHandle track)
    {
        if (!track.IsValid)
            return default;

        var result = KlAudioNative.TrackGetCursorState(
            track.Value,
            out var frame,
            out var lengthFrames,
            out var sampleRate,
            out var isPlaying,
            out var atEnd);

        if (result != KlAudioResult.Ok)
            return default;

        var clampedFrame = frame <= long.MaxValue ? (long)frame : long.MaxValue;
        return new AudioTrackCursorState(
            clampedFrame,
            lengthFrames,
            (int)sampleRate,
            isPlaying != 0,
            atEnd != 0);
    }

    public void SetTrackLooping(AudioTrackHandle track, bool looping)
    {
        if (!track.IsValid)
            return;

        _ = KlAudioNative.TrackSetLooping(track.Value, looping ? 1 : 0);
    }

    public void SetTrackVolume(AudioTrackHandle track, float volume)
    {
        if (!track.IsValid)
            return;

        _ = KlAudioNative.TrackSetVolume(track.Value, sanitizeVolume(volume));
    }

    public void SetTrackPan(AudioTrackHandle track, float pan)
    {
        if (!track.IsValid)
            return;

        _ = KlAudioNative.TrackSetPan(track.Value, sanitizePan(pan));
    }

    public void SetTrackPitch(AudioTrackHandle track, float pitch)
    {
        if (!track.IsValid)
            return;

        _ = KlAudioNative.TrackSetPitch(track.Value, sanitizePitch(pitch));
    }

    public AudioSampleHandle CreateSampleFromMemory(ReadOnlySpan<byte> encodedData)
    {
        if (Volatile.Read(ref engine) == 0 || encodedData.IsEmpty)
            return AudioSampleHandle.Invalid;

        fixed (byte* dataPtr = encodedData)
        {
            var result = KlAudioNative.SampleCreateFromMemory(dataPtr, (nuint)encodedData.Length, out var createdSample);
            return result == KlAudioResult.Ok && createdSample != 0
                ? new AudioSampleHandle(createdSample)
                : AudioSampleHandle.Invalid;
        }
    }

    public void DestroySample(AudioSampleHandle sample)
    {
        if (!sample.IsValid)
            return;

        KlAudioNative.SampleDestroy(sample.Value);
    }

    public AudioChannelHandle PlaySample(AudioSampleHandle sample, AudioBusHandle bus, float volume, float pan, float pitch)
    {
        var currentEngine = Volatile.Read(ref engine);
        if (currentEngine == 0 || !sample.IsValid)
            return AudioChannelHandle.Invalid;

        var result = KlAudioNative.SamplePlay(
            currentEngine,
            sample.Value,
            bus.Value,
            sanitizeVolume(volume),
            sanitizePan(pan),
            sanitizePitch(pitch),
            out var createdChannel);

        return result == KlAudioResult.Ok && createdChannel != 0
            ? new AudioChannelHandle(createdChannel)
            : AudioChannelHandle.Invalid;
    }

    public void DestroyChannel(AudioChannelHandle channel)
    {
        if (!channel.IsValid)
            return;

        KlAudioNative.ChannelDestroy(channel.Value);
    }

    public void StopChannel(AudioChannelHandle channel)
    {
        if (!channel.IsValid)
            return;

        _ = KlAudioNative.ChannelStop(channel.Value);
    }

    public bool IsChannelPlaying(AudioChannelHandle channel)
        => channel.IsValid && KlAudioNative.ChannelIsPlaying(channel.Value) != 0;

    public void SetChannelVolume(AudioChannelHandle channel, float volume)
    {
        if (!channel.IsValid)
            return;

        _ = KlAudioNative.ChannelSetVolume(channel.Value, sanitizeVolume(volume));
    }

    public void SetChannelPan(AudioChannelHandle channel, float pan)
    {
        if (!channel.IsValid)
            return;

        _ = KlAudioNative.ChannelSetPan(channel.Value, sanitizePan(pan));
    }

    public void SetChannelPitch(AudioChannelHandle channel, float pitch)
    {
        if (!channel.IsValid)
            return;

        _ = KlAudioNative.ChannelSetPitch(channel.Value, sanitizePitch(pitch));
    }

    public void Dispose()
    {
        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
        }

        Shutdown();
    }

    internal bool ReadPcmFrames(Span<float> destination, out ulong framesRead)
    {
        framesRead = 0;

        var currentEngine = Volatile.Read(ref engine);
        var channels = GetDeviceInfo().Channels;
        if (currentEngine == 0 || channels <= 0 || destination.IsEmpty)
            return false;

        var frameCount = (ulong)(destination.Length / channels);
        if (frameCount == 0)
            return true;

        fixed (float* dstPtr = destination)
        {
            var result = KlAudioNative.EngineReadPcmFrames(currentEngine, dstPtr, frameCount, out framesRead);
            return result == KlAudioResult.Ok;
        }
    }

    internal int ActivePcmBridgeCount
    {
        get
        {
            lock (bridgeLock)
                return pcmBridges.Count;
        }
    }

    private void freeAllPcmBridges()
    {
        PcmSourceBridge[] snapshot;

        lock (bridgeLock)
        {
            if (pcmBridges.Count == 0)
                return;

            snapshot = new PcmSourceBridge[pcmBridges.Count];
            pcmBridges.Values.CopyTo(snapshot, 0);
            pcmBridges.Clear();
        }

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].FreeHandle();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ulong onPcmRead(nint userData, float* dstFrames, ulong frameCount)
    {
        if (userData == 0 || dstFrames == null || frameCount == 0)
            return 0;

        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            if (handle.Target is not PcmSourceBridge bridge)
                return 0;

            var channels = bridge.Channels;
            if (channels <= 0)
                return 0;

            var maxFrames = (ulong)(int.MaxValue / channels);
            var clampedFrames = frameCount < maxFrames ? (int)frameCount : (int)maxFrames;
            var span = new Span<float>(dstFrames, clampedFrames * channels);

            var read = bridge.Source.ReadFrames(span);
            if (read <= 0)
                return 0;

            return (ulong)(read < clampedFrames ? read : clampedFrames);
        }
        catch
        {
            // Never allow managed exceptions to unwind across native audio thread frames.
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int onPcmSeek(nint userData, long frameIndex)
    {
        if (userData == 0 || frameIndex < 0)
            return 0;

        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            if (handle.Target is not PcmSourceBridge bridge)
                return 0;

            return bridge.Source.Seek(frameIndex) ? 1 : 0;
        }
        catch
        {
            // Never allow managed exceptions to unwind across native frames.
            return 0;
        }
    }

    private static float sanitizeVolume(float value)
        => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 1f;

    private static float sanitizePan(float value)
        => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;

    private static float sanitizePitch(float value)
        => float.IsFinite(value) && value > 0f ? value : 1f;

    private sealed class PcmSourceBridge
    {
        private GCHandle selfHandle;

        public PcmSourceBridge(IPcmAudioSource source)
        {
            Source = source;
            Channels = source.ChannelCount;
        }

        public IPcmAudioSource Source { get; }

        public int Channels { get; }

        public void AttachHandle(GCHandle handle)
            => selfHandle = handle;

        public void FreeHandle()
        {
            if (selfHandle.IsAllocated)
                selfHandle.Free();
        }
    }
}
