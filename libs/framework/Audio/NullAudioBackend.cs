using System.Buffers.Binary;

namespace kajarlabs.Framework.Audio;

internal sealed class NullAudioBackend : IAudioBackend
{
    internal const int DEFAULT_SAMPLE_RATE = 48_000;
    internal const int DEFAULT_CHANNELS = 2;
    internal const int DEFAULT_PERIOD_FRAMES = 480;
    private const long default_virtual_track_frames = DEFAULT_SAMPLE_RATE;
    private const double default_virtual_sample_duration_ms = 250.0;

    private readonly Lock stateLock = new();
    private readonly Dictionary<nint, VirtualBus> buses = [];
    private readonly Dictionary<nint, VirtualTrack> tracksByHandle = [];
    private readonly List<VirtualTrack> activeTracks = [];
    private readonly Dictionary<nint, VirtualSample> samples = [];
    private readonly Dictionary<nint, VirtualChannel> channelsByHandle = [];
    private readonly List<VirtualChannel> activeChannels = [];
    private readonly float[] pcmScratchBuffer = new float[1024 * DEFAULT_CHANNELS];

    private nint nextHandle;
    private bool initialized;
    private bool disposed;

    public bool IsInitialized
    {
        get
        {
            lock (stateLock)
                return initialized;
        }
    }

    public bool Initialize()
    {
        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (initialized)
                return true;

            initialized = true;
            return true;
        }
    }

    public void Shutdown()
    {
        lock (stateLock)
        {
            if (!initialized)
                return;

            initialized = false;
            buses.Clear();
            tracksByHandle.Clear();
            activeTracks.Clear();
            samples.Clear();
            channelsByHandle.Clear();
            activeChannels.Clear();
        }
    }

    public void Update(double elapsedMilliseconds)
    {
        if (!double.IsFinite(elapsedMilliseconds) || elapsedMilliseconds <= 0)
            return;

        lock (stateLock)
        {
            if (!initialized)
                return;

            for (var i = 0; i < activeTracks.Count; i++)
            {
                var track = activeTracks[i];
                if (!track.IsPlaying)
                    continue;

                var frameDelta = (elapsedMilliseconds / 1000.0) * track.SampleRate * track.Pitch;
                if (frameDelta <= 0)
                    continue;

                if (track.PcmSource is { } pcmSource)
                {
                    advancePcmTrackLocked(track, pcmSource, frameDelta);
                    continue;
                }

                track.FramePosition += frameDelta;

                if (track.LengthInFrames > 0 && track.FramePosition >= track.LengthInFrames)
                {
                    if (track.Looping)
                    {
                        track.FramePosition %= track.LengthInFrames;
                        track.AtEnd = false;
                    }
                    else
                    {
                        track.FramePosition = track.LengthInFrames;
                        track.IsPlaying = false;
                        track.AtEnd = true;
                    }
                }
            }

            for (var i = 0; i < activeChannels.Count; i++)
            {
                var channel = activeChannels[i];
                if (!channel.IsPlaying)
                    continue;

                var advanceMs = elapsedMilliseconds * channel.Pitch;
                if (advanceMs <= 0)
                    continue;

                channel.ElapsedMs += advanceMs;

                if (channel.ElapsedMs >= channel.DurationMs)
                {
                    channel.ElapsedMs = channel.DurationMs;
                    channel.IsPlaying = false;
                }
            }
        }
    }

    public AudioDeviceInfo GetDeviceInfo()
        => new(DEFAULT_SAMPLE_RATE, DEFAULT_CHANNELS, DEFAULT_PERIOD_FRAMES);

    public AudioBusHandle CreateBus(AudioBusHandle parentBus)
    {
        lock (stateLock)
        {
            if (!initialized)
                return AudioBusHandle.Invalid;

            if (parentBus.IsValid && !buses.ContainsKey(parentBus.Value))
                return AudioBusHandle.Invalid;

            var handle = allocateHandle();
            buses[handle] = new VirtualBus(parentBus);
            return new AudioBusHandle(handle);
        }
    }

    public void DestroyBus(AudioBusHandle bus)
    {
        if (!bus.IsValid)
            return;

        lock (stateLock)
            buses.Remove(bus.Value);
    }

    public void SetBusVolume(AudioBusHandle bus, float volume)
    {
        lock (stateLock)
        {
            if (buses.TryGetValue(bus.Value, out var entry))
                entry.Volume = sanitizeVolume(volume);
        }
    }

    public void SetBusPan(AudioBusHandle bus, float pan)
    {
        lock (stateLock)
        {
            if (buses.TryGetValue(bus.Value, out var entry))
                entry.Pan = sanitizePan(pan);
        }
    }

    public void SetBusPitch(AudioBusHandle bus, float pitch)
    {
        lock (stateLock)
        {
            if (buses.TryGetValue(bus.Value, out var entry))
                entry.Pitch = sanitizePitch(pitch);
        }
    }

    public AudioTrackHandle CreateTrackFromMemory(AudioBusHandle bus, ReadOnlySpan<byte> encodedData)
    {
        if (encodedData.IsEmpty)
            return AudioTrackHandle.Invalid;

        var (sampleRate, lengthInFrames) = probeVirtualFormat(encodedData, default_virtual_track_frames);
        return CreateVirtualTrack(bus, sampleRate, lengthInFrames);
    }

    public AudioTrackHandle CreateTrackFromPcmSource(AudioBusHandle bus, IPcmAudioSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.SampleRate <= 0 || source.ChannelCount is < 1 or > DEFAULT_CHANNELS || source.LengthInFrames < -1)
            return AudioTrackHandle.Invalid;

        lock (stateLock)
        {
            if (!initialized)
                return AudioTrackHandle.Invalid;

            if (bus.IsValid && !buses.ContainsKey(bus.Value))
                return AudioTrackHandle.Invalid;

            var handle = allocateHandle();
            var track = new VirtualTrack(handle, bus, source.SampleRate, source.LengthInFrames, source.ChannelCount, source);
            tracksByHandle[handle] = track;
            activeTracks.Add(track);
            return new AudioTrackHandle(handle);
        }
    }

    internal AudioTrackHandle CreateVirtualTrack(AudioBusHandle bus, int sampleRate, long lengthInFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(lengthInFrames, -1);

        lock (stateLock)
        {
            if (!initialized)
                return AudioTrackHandle.Invalid;

            if (bus.IsValid && !buses.ContainsKey(bus.Value))
                return AudioTrackHandle.Invalid;

            var handle = allocateHandle();
            var track = new VirtualTrack(handle, bus, sampleRate, lengthInFrames, DEFAULT_CHANNELS, pcmSource: null);
            tracksByHandle[handle] = track;
            activeTracks.Add(track);
            return new AudioTrackHandle(handle);
        }
    }

    public void DestroyTrack(AudioTrackHandle track)
    {
        if (!track.IsValid)
            return;

        lock (stateLock)
        {
            if (tracksByHandle.Remove(track.Value, out var entry))
                activeTracks.Remove(entry);
        }
    }

    public void StartTrack(AudioTrackHandle track)
    {
        lock (stateLock)
        {
            if (!tracksByHandle.TryGetValue(track.Value, out var entry))
                return;

            if (entry.AtEnd)
            {
                if (entry.PcmSource is { } pcmSource)
                {
                    if (pcmSource.CanSeek && pcmSource.Seek(0))
                    {
                        entry.FramePosition = 0;
                        entry.PendingFrames = 0;
                        entry.AtEnd = false;
                    }
                }
                else if (entry.LengthInFrames > 0)
                {
                    entry.FramePosition = 0;
                    entry.AtEnd = false;
                }
            }

            if (!entry.AtEnd)
                entry.IsPlaying = true;
        }
    }

    public void StopTrack(AudioTrackHandle track)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
                entry.IsPlaying = false;
        }
    }

    public bool SeekTrackPcm(AudioTrackHandle track, long frameIndex)
    {
        if (frameIndex < 0)
            return false;

        lock (stateLock)
        {
            if (!tracksByHandle.TryGetValue(track.Value, out var entry))
                return false;

            if (entry.LengthInFrames > 0 && frameIndex > entry.LengthInFrames)
                frameIndex = entry.LengthInFrames;

            if (entry.PcmSource is { } pcmSource)
            {
                if (!pcmSource.CanSeek || !pcmSource.Seek(frameIndex))
                    return false;

                entry.PendingFrames = 0;
            }

            entry.FramePosition = frameIndex;
            entry.AtEnd = entry.LengthInFrames > 0 && frameIndex >= entry.LengthInFrames;

            if (entry.AtEnd)
                entry.IsPlaying = false;

            return true;
        }
    }

    public AudioTrackCursorState GetTrackCursorState(AudioTrackHandle track)
    {
        lock (stateLock)
        {
            if (!tracksByHandle.TryGetValue(track.Value, out var entry))
                return default;

            var frame = (long)entry.FramePosition;
            if (entry.LengthInFrames > 0 && frame > entry.LengthInFrames)
                frame = entry.LengthInFrames;

            return new AudioTrackCursorState(frame, entry.LengthInFrames, entry.SampleRate, entry.IsPlaying, entry.AtEnd);
        }
    }

    public void SetTrackLooping(AudioTrackHandle track, bool looping)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
                entry.Looping = looping;
        }
    }

    public void SetTrackVolume(AudioTrackHandle track, float volume)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
                entry.Volume = sanitizeVolume(volume);
        }
    }

    public void SetTrackPan(AudioTrackHandle track, float pan)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
                entry.Pan = sanitizePan(pan);
        }
    }

    public void SetTrackPitch(AudioTrackHandle track, float pitch)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
                entry.Pitch = sanitizePitch(pitch);
        }
    }

    public AudioSampleHandle CreateSampleFromMemory(ReadOnlySpan<byte> encodedData)
    {
        if (encodedData.IsEmpty)
            return AudioSampleHandle.Invalid;

        var defaultSampleFrames = (long)(DEFAULT_SAMPLE_RATE * (default_virtual_sample_duration_ms / 1000.0));
        var (sampleRate, lengthInFrames) = probeVirtualFormat(encodedData, defaultSampleFrames);
        var durationMs = lengthInFrames > 0
            ? (lengthInFrames * 1000.0) / sampleRate
            : default_virtual_sample_duration_ms;

        return CreateVirtualSample(durationMs);
    }

    internal AudioSampleHandle CreateVirtualSample(double durationMilliseconds)
    {
        if (!double.IsFinite(durationMilliseconds) || durationMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(durationMilliseconds), durationMilliseconds, "Sample duration must be a finite positive value.");

        lock (stateLock)
        {
            if (!initialized)
                return AudioSampleHandle.Invalid;

            var handle = allocateHandle();
            samples[handle] = new VirtualSample(durationMilliseconds);
            return new AudioSampleHandle(handle);
        }
    }

    public void DestroySample(AudioSampleHandle sample)
    {
        if (!sample.IsValid)
            return;

        lock (stateLock)
            samples.Remove(sample.Value);
    }

    public AudioChannelHandle PlaySample(AudioSampleHandle sample, AudioBusHandle bus, float volume, float pan, float pitch)
    {
        lock (stateLock)
        {
            if (!initialized || !samples.TryGetValue(sample.Value, out var sampleEntry))
                return AudioChannelHandle.Invalid;

            if (bus.IsValid && !buses.ContainsKey(bus.Value))
                return AudioChannelHandle.Invalid;

            var handle = allocateHandle();
            var channel = new VirtualChannel(
                handle,
                bus,
                sampleEntry.DurationMs,
                sanitizeVolume(volume),
                sanitizePan(pan),
                sanitizePitch(pitch));

            channelsByHandle[handle] = channel;
            activeChannels.Add(channel);
            return new AudioChannelHandle(handle);
        }
    }

    public void DestroyChannel(AudioChannelHandle channel)
    {
        if (!channel.IsValid)
            return;

        lock (stateLock)
        {
            if (channelsByHandle.Remove(channel.Value, out var entry))
                activeChannels.Remove(entry);
        }
    }

    public void StopChannel(AudioChannelHandle channel)
    {
        lock (stateLock)
        {
            if (channelsByHandle.TryGetValue(channel.Value, out var entry))
                entry.IsPlaying = false;
        }
    }

    public bool IsChannelPlaying(AudioChannelHandle channel)
    {
        lock (stateLock)
            return channelsByHandle.TryGetValue(channel.Value, out var entry) && entry.IsPlaying;
    }

    public void SetChannelVolume(AudioChannelHandle channel, float volume)
    {
        lock (stateLock)
        {
            if (channelsByHandle.TryGetValue(channel.Value, out var entry))
                entry.Volume = sanitizeVolume(volume);
        }
    }

    public void SetChannelPan(AudioChannelHandle channel, float pan)
    {
        lock (stateLock)
        {
            if (channelsByHandle.TryGetValue(channel.Value, out var entry))
                entry.Pan = sanitizePan(pan);
        }
    }

    public void SetChannelPitch(AudioChannelHandle channel, float pitch)
    {
        lock (stateLock)
        {
            if (channelsByHandle.TryGetValue(channel.Value, out var entry))
                entry.Pitch = sanitizePitch(pitch);
        }
    }

    public void Dispose()
    {
        lock (stateLock)
        {
            if (disposed)
                return;

            disposed = true;
            initialized = false;
            buses.Clear();
            tracksByHandle.Clear();
            activeTracks.Clear();
            samples.Clear();
            channelsByHandle.Clear();
            activeChannels.Clear();
        }
    }

    internal bool TryGetBusParameters(AudioBusHandle bus, out float volume, out float pan, out float pitch)
    {
        lock (stateLock)
        {
            if (buses.TryGetValue(bus.Value, out var entry))
            {
                volume = entry.Volume;
                pan = entry.Pan;
                pitch = entry.Pitch;
                return true;
            }
        }

        volume = 0;
        pan = 0;
        pitch = 0;
        return false;
    }

    internal bool TryGetTrackParameters(AudioTrackHandle track, out float volume, out float pan, out float pitch, out bool looping)
    {
        lock (stateLock)
        {
            if (tracksByHandle.TryGetValue(track.Value, out var entry))
            {
                volume = entry.Volume;
                pan = entry.Pan;
                pitch = entry.Pitch;
                looping = entry.Looping;
                return true;
            }
        }

        volume = 0;
        pan = 0;
        pitch = 0;
        looping = false;
        return false;
    }

    internal bool TryGetChannelParameters(AudioChannelHandle channel, out float volume, out float pan, out float pitch)
    {
        lock (stateLock)
        {
            if (channelsByHandle.TryGetValue(channel.Value, out var entry))
            {
                volume = entry.Volume;
                pan = entry.Pan;
                pitch = entry.Pitch;
                return true;
            }
        }

        volume = 0;
        pan = 0;
        pitch = 0;
        return false;
    }

    private void advancePcmTrackLocked(VirtualTrack track, IPcmAudioSource source, double frameDelta)
    {
        track.PendingFrames += frameDelta;
        var framesRemaining = (long)track.PendingFrames;
        track.PendingFrames -= framesRemaining;

        if (framesRemaining <= 0)
            return;

        var maxChunkFrames = pcmScratchBuffer.Length / track.Channels;

        while (framesRemaining > 0 && track.IsPlaying)
        {
            var requestedFrames = (int)Math.Min(framesRemaining, maxChunkFrames);
            var slice = pcmScratchBuffer.AsSpan(0, requestedFrames * track.Channels);
            slice.Clear();

            var readFrames = Math.Clamp(source.ReadFrames(slice), 0, requestedFrames);
            track.FramePosition += readFrames;
            framesRemaining -= readFrames;

            var hitFiniteLength = track.LengthInFrames > 0 && track.FramePosition >= track.LengthInFrames;
            var hitEof = readFrames < requestedFrames;

            if (!hitEof && !hitFiniteLength)
                continue;

            if (track.Looping && source.CanSeek && source.Seek(0))
            {
                track.FramePosition = 0;
                track.PendingFrames = 0;
                track.AtEnd = false;

                if (readFrames == 0)
                    break;

                continue;
            }

            if (track.LengthInFrames > 0 && track.FramePosition > track.LengthInFrames)
                track.FramePosition = track.LengthInFrames;

            track.IsPlaying = false;
            track.AtEnd = true;
            break;
        }
    }

    private nint allocateHandle()
    {
        nextHandle++;
        if (nextHandle == 0)
            nextHandle = 1;

        return nextHandle;
    }

    private static float sanitizeVolume(float value)
        => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 1f;

    private static float sanitizePan(float value)
        => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;

    private static float sanitizePitch(float value)
        => float.IsFinite(value) && value > 0f ? value : 1f;

    private static (int SampleRate, long LengthInFrames) probeVirtualFormat(ReadOnlySpan<byte> data, long fallbackFrames)
    {
        // Minimal zero-allocation RIFF/WAVE header inspection so WAV test fixtures carry exact virtual duration.
        if (data.Length >= 44
            && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F'
            && data[8] == (byte)'W' && data[9] == (byte)'A' && data[10] == (byte)'V' && data[11] == (byte)'E')
        {
            var offset = 12;
            var sampleRate = 0;
            var blockAlign = 0;
            var dataBytes = -1L;

            while (offset + 8 <= data.Length)
            {
                var chunkId = data.Slice(offset, 4);
                var chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
                var payloadOffset = offset + 8;

                if (payloadOffset + chunkSize > data.Length)
                    break;

                if (chunkId[0] == (byte)'f' && chunkId[1] == (byte)'m' && chunkId[2] == (byte)'t' && chunkId[3] == (byte)' ' && chunkSize >= 16)
                {
                    sampleRate = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(payloadOffset + 4, 4));
                    blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(payloadOffset + 12, 2));
                }
                else if (chunkId[0] == (byte)'d' && chunkId[1] == (byte)'a' && chunkId[2] == (byte)'t' && chunkId[3] == (byte)'a')
                {
                    dataBytes = chunkSize;
                }

                if (sampleRate > 0 && blockAlign > 0 && dataBytes >= 0)
                    return (sampleRate, dataBytes / blockAlign);

                var paddedSize = chunkSize + (chunkSize & 1u);
                offset = payloadOffset + (int)paddedSize;
            }
        }

        return (DEFAULT_SAMPLE_RATE, fallbackFrames);
    }

    private sealed class VirtualBus
    {
        public VirtualBus(AudioBusHandle parentBus)
        {
            ParentBus = parentBus;
        }

        public AudioBusHandle ParentBus { get; }

        public float Volume { get; set; } = 1f;

        public float Pan { get; set; }

        public float Pitch { get; set; } = 1f;
    }

    private sealed class VirtualTrack
    {
        public VirtualTrack(nint handle, AudioBusHandle bus, int sampleRate, long lengthInFrames, int channels, IPcmAudioSource? pcmSource)
        {
            Handle = handle;
            Bus = bus;
            SampleRate = sampleRate;
            LengthInFrames = lengthInFrames;
            Channels = channels;
            PcmSource = pcmSource;
        }

        public nint Handle { get; }

        public AudioBusHandle Bus { get; }

        public int SampleRate { get; }

        public long LengthInFrames { get; }

        public int Channels { get; }

        public IPcmAudioSource? PcmSource { get; }

        public double FramePosition { get; set; }

        public double PendingFrames { get; set; }

        public bool IsPlaying { get; set; }

        public bool AtEnd { get; set; }

        public bool Looping { get; set; }

        public float Volume { get; set; } = 1f;

        public float Pan { get; set; }

        public float Pitch { get; set; } = 1f;
    }

    private sealed class VirtualSample
    {
        public VirtualSample(double durationMs)
        {
            DurationMs = durationMs;
        }

        public double DurationMs { get; }
    }

    private sealed class VirtualChannel
    {
        public VirtualChannel(nint handle, AudioBusHandle bus, double durationMs, float volume, float pan, float pitch)
        {
            Handle = handle;
            Bus = bus;
            DurationMs = durationMs;
            Volume = volume;
            Pan = pan;
            Pitch = pitch;
            IsPlaying = true;
        }

        public nint Handle { get; }

        public AudioBusHandle Bus { get; }

        public double DurationMs { get; }

        public double ElapsedMs { get; set; }

        public bool IsPlaying { get; set; }

        public float Volume { get; set; }

        public float Pan { get; set; }

        public float Pitch { get; set; }
    }
}
