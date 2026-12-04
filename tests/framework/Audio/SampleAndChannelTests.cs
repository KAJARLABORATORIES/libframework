using System.Buffers.Binary;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class SampleAndChannelTests
{
    [Fact]
    public void SampleEnforcesConcurrencyLimitAndReapsFinishedChannels()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new NullAudioBackend();
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        var wav = createSilentWav(sampleRate: 10_000, channels: 1, frames: 2_000); // 200 ms
        using var sample = manager.CreateSampleFromMemory("hit", wav)!;
        sample.PlaybackConcurrency = 2;

        var ch1 = sample.Play();
        var ch2 = sample.Play();
        var ch3 = sample.Play();

        Assert.NotNull(ch1);
        Assert.NotNull(ch2);
        Assert.Null(ch3);
        Assert.Equal(2, sample.ActiveChannelCount);
        Assert.True(ch1.IsPlaying);
        Assert.True(ch2.IsPlaying);

        // Advance past 200 ms so AudioManager.Update reaps finished channels automatically.
        manager.Update(250.0);
        Assert.Equal(0, sample.ActiveChannelCount);
        Assert.True(ch1.IsDisposed);
        Assert.True(ch2.IsDisposed);

        // New channels can now play again.
        using var ch4 = sample.Play();
        Assert.NotNull(ch4);
        Assert.Equal(1, sample.ActiveChannelCount);
    }

    [Fact]
    public void SampleChannelCombinesSampleAndChannelAdjustments()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        manager.Mixer.Master.Volume.Value = 0.5;
        manager.Mixer.Samples.Volume.Value = 0.8;

        var wav = createSilentWav(sampleRate: 10_000, channels: 1, frames: 5_000);
        using var sample = manager.CreateSampleFromMemory("click", wav)!;
        sample.Volume.Value = 0.5;
        sample.Balance.Value = 0.25;
        sample.Frequency.Value = 1.5;

        using var channel = sample.Play()!;
        channel.Volume.Value = 0.5;
        channel.Balance.Value = 0.25;
        channel.Frequency.Value = 2.0;

        // Effective aggregate across Master (0.5) * Samples (0.8) * Sample (0.5) * Channel (0.5) = 0.1.
        Assert.Equal(0.1, channel.AggregateVolume, precision: 6);
        Assert.Equal(0.5, channel.AggregateBalance, precision: 6);
        Assert.Equal(3.0, channel.AggregateFrequency, precision: 6);

        channel.Stop();
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void StoreOwnedSampleIgnoresExternalDispose()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        var wav = createSilentWav(sampleRate: 10_000, channels: 1, frames: 1_000);
        var sample = manager.CreateSampleFromMemory("cached-hit", wav, ownedByStore: true)!;

        sample.Dispose();
        Assert.False(sample.IsDisposed);

        using var channel = sample.Play();
        Assert.NotNull(channel);

        sample.DisposeInternal(notifyManager: true);
        Assert.True(sample.IsDisposed);
    }

    private static byte[] createSilentWav(int sampleRate, short channels, int frames)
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
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(20, 2), 1);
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
