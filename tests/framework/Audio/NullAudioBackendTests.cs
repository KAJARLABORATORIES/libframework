using System.Buffers.Binary;
using kajarlabs.Framework.Audio;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class NullAudioBackendTests
{
    [Fact]
    public void InitializeShutdownAndDisposeAreIdempotent()
    {
        using var backend = new NullAudioBackend();

        Assert.False(backend.IsInitialized);
        Assert.True(backend.Initialize());
        Assert.True(backend.IsInitialized);
        Assert.True(backend.Initialize());

        var deviceInfo = backend.GetDeviceInfo();
        Assert.Equal(NullAudioBackend.DEFAULT_SAMPLE_RATE, deviceInfo.SampleRate);
        Assert.Equal(NullAudioBackend.DEFAULT_CHANNELS, deviceInfo.Channels);
        Assert.Equal(NullAudioBackend.DEFAULT_PERIOD_FRAMES, deviceInfo.PeriodFrames);

        backend.Shutdown();
        Assert.False(backend.IsInitialized);
        backend.Shutdown();

        // Can re-initialize across host run cycles before Dispose.
        Assert.True(backend.Initialize());
        Assert.True(backend.IsInitialized);

        backend.Dispose();
        backend.Dispose();
        Assert.False(backend.IsInitialized);
        Assert.Throws<ObjectDisposedException>(() => backend.Initialize());
    }

    [Fact]
    public void BusLifecycleAndParameterSanitization()
    {
        using var backend = new NullAudioBackend();
        Assert.False(backend.CreateBus(AudioBusHandle.Invalid).IsValid);

        backend.Initialize();

        var master = backend.CreateBus(AudioBusHandle.Invalid);
        var child = backend.CreateBus(master);
        Assert.True(master.IsValid);
        Assert.True(child.IsValid);
        Assert.NotEqual(master, child);

        backend.SetBusVolume(child, 0.4f);
        backend.SetBusPan(child, -0.75f);
        backend.SetBusPitch(child, 1.5f);

        Assert.True(backend.TryGetBusParameters(child, out var volume, out var pan, out var pitch));
        Assert.Equal(0.4f, volume);
        Assert.Equal(-0.75f, pan);
        Assert.Equal(1.5f, pitch);

        // Out-of-range and non-finite inputs are clamped/sanitized.
        backend.SetBusVolume(child, 3.0f);
        backend.SetBusPan(child, -5.0f);
        backend.SetBusPitch(child, float.NaN);

        Assert.True(backend.TryGetBusParameters(child, out volume, out pan, out pitch));
        Assert.Equal(1.0f, volume);
        Assert.Equal(-1.0f, pan);
        Assert.Equal(1.0f, pitch);

        backend.DestroyBus(child);
        Assert.False(backend.TryGetBusParameters(child, out _, out _, out _));
        Assert.False(backend.CreateBus(child).IsValid);
    }

    [Fact]
    public void TrackPlaybackAdvancesCursorDeterministicallyAndCompletes()
    {
        using var backend = new NullAudioBackend();
        backend.Initialize();

        var bus = backend.CreateBus(AudioBusHandle.Invalid);
        var wav = createMinimalWav(sampleRate: 48_000, channels: 2, frames: 48_000);
        var track = backend.CreateTrackFromMemory(bus, wav);
        Assert.True(track.IsValid);

        var initial = backend.GetTrackCursorState(track);
        Assert.Equal(0, initial.Frame);
        Assert.Equal(48_000, initial.LengthInFrames);
        Assert.Equal(48_000, initial.SampleRate);
        Assert.False(initial.IsPlaying);
        Assert.False(initial.AtEnd);

        // Stopped track does not advance.
        backend.Update(250.0);
        Assert.Equal(0, backend.GetTrackCursorState(track).Frame);

        backend.StartTrack(track);
        backend.Update(500.0);

        var mid = backend.GetTrackCursorState(track);
        Assert.True(mid.IsPlaying);
        Assert.False(mid.AtEnd);
        Assert.Equal(24_000, mid.Frame);

        // Advance past the end -> clamps and stops.
        backend.Update(600.0);
        var ended = backend.GetTrackCursorState(track);
        Assert.False(ended.IsPlaying);
        Assert.True(ended.AtEnd);
        Assert.Equal(48_000, ended.Frame);

        // Restarting an ended track resets cursor to 0.
        backend.StartTrack(track);
        var restarted = backend.GetTrackCursorState(track);
        Assert.True(restarted.IsPlaying);
        Assert.False(restarted.AtEnd);
        Assert.Equal(0, restarted.Frame);
    }

    [Fact]
    public void TrackLoopingPitchAndSeekBehaveDeterministically()
    {
        using var backend = new NullAudioBackend();
        backend.Initialize();

        var track = backend.CreateVirtualTrack(AudioBusHandle.Invalid, sampleRate: 1_000, lengthInFrames: 1_000);
        backend.SetTrackLooping(track, true);
        backend.SetTrackPitch(track, 2.0f);
        backend.SetTrackVolume(track, 0.5f);
        backend.SetTrackPan(track, 0.25f);

        Assert.True(backend.TryGetTrackParameters(track, out var vol, out var pan, out var pitch, out var looping));
        Assert.Equal(0.5f, vol);
        Assert.Equal(0.25f, pan);
        Assert.Equal(2.0f, pitch);
        Assert.True(looping);

        backend.StartTrack(track);
        backend.Update(600.0); // 600ms * 1000Hz * 2.0 = 1200 frames -> wraps to 200

        var looped = backend.GetTrackCursorState(track);
        Assert.True(looped.IsPlaying);
        Assert.False(looped.AtEnd);
        Assert.Equal(200, looped.Frame);

        Assert.True(backend.SeekTrackPcm(track, 750));
        Assert.Equal(750, backend.GetTrackCursorState(track).Frame);
        Assert.False(backend.SeekTrackPcm(track, -1));

        backend.StopTrack(track);
        Assert.False(backend.GetTrackCursorState(track).IsPlaying);

        backend.DestroyTrack(track);
        Assert.Equal(default, backend.GetTrackCursorState(track));
    }

    [Fact]
    public void SampleAndChannelPlaybackCompletesAndSupportsStop()
    {
        using var backend = new NullAudioBackend();
        backend.Initialize();

        Assert.False(backend.CreateSampleFromMemory(ReadOnlySpan<byte>.Empty).IsValid);

        var wav = createMinimalWav(sampleRate: 10_000, channels: 1, frames: 2_000); // 200 ms
        var sample = backend.CreateSampleFromMemory(wav);
        Assert.True(sample.IsValid);

        var bus = backend.CreateBus(AudioBusHandle.Invalid);
        var channelA = backend.PlaySample(sample, bus, volume: 0.8f, pan: -0.2f, pitch: 1.0f);
        var channelB = backend.PlaySample(sample, bus, volume: 0.6f, pan: 0.3f, pitch: 2.0f);
        Assert.True(channelA.IsValid);
        Assert.True(channelB.IsValid);
        Assert.True(backend.IsChannelPlaying(channelA));
        Assert.True(backend.IsChannelPlaying(channelB));

        // 100 ms: channelB (2x pitch -> 200ms elapsed) completes, channelA (1x -> 100ms) stays playing.
        backend.Update(100.0);
        Assert.True(backend.IsChannelPlaying(channelA));
        Assert.False(backend.IsChannelPlaying(channelB));

        backend.SetChannelVolume(channelA, 0.3f);
        backend.SetChannelPan(channelA, 0.5f);
        backend.SetChannelPitch(channelA, 1.25f);
        Assert.True(backend.TryGetChannelParameters(channelA, out var vol, out var pan, out var pitch));
        Assert.Equal(0.3f, vol);
        Assert.Equal(0.5f, pan);
        Assert.Equal(1.25f, pitch);

        backend.StopChannel(channelA);
        Assert.False(backend.IsChannelPlaying(channelA));

        backend.DestroyChannel(channelA);
        backend.DestroyChannel(channelB);
        backend.DestroySample(sample);
        Assert.False(backend.PlaySample(sample, bus, 1f, 0f, 1f).IsValid);
    }

    private static byte[] createMinimalWav(int sampleRate, short channels, int frames)
    {
        const short bits_per_sample = 16;
        var blockAlign = (short)(channels * (bits_per_sample / 8));
        var byteRate = sampleRate * blockAlign;
        var dataSize = frames * blockAlign;
        var buffer = new byte[44 + dataSize];

        buffer[0] = (byte)'R';
        buffer[1] = (byte)'I';
        buffer[2] = (byte)'F';
        buffer[3] = (byte)'F';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), (uint)(36 + dataSize));
        buffer[8] = (byte)'W';
        buffer[9] = (byte)'A';
        buffer[10] = (byte)'V';
        buffer[11] = (byte)'E';

        buffer[12] = (byte)'f';
        buffer[13] = (byte)'m';
        buffer[14] = (byte)'t';
        buffer[15] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(22, 2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(24, 4), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(28, 4), (uint)byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(32, 2), (ushort)blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(34, 2), (ushort)bits_per_sample);

        buffer[36] = (byte)'d';
        buffer[37] = (byte)'a';
        buffer[38] = (byte)'t';
        buffer[39] = (byte)'a';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(40, 4), (uint)dataSize);

        return buffer;
    }
}
