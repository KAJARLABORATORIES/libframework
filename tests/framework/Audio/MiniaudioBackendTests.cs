using kajarlabs.Framework.Audio;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Tests.Timing;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class MiniaudioBackendTests
{
    [Fact]
    public void NativeAbiVersionMatchesExpected()
    {
        Assert.Equal(KlAudioNative.EXPECTED_ABI_VERSION, KlAudioNative.AbiVersion());
    }

    [Fact]
    public void InitializeShutdownAndReinitializeWorkInNoDeviceMode()
    {
        using var backend = new MiniaudioBackend(noDevice: true);

        Assert.False(backend.IsInitialized);
        Assert.True(backend.Initialize());
        Assert.True(backend.IsInitialized);

        var info = backend.GetDeviceInfo();
        Assert.Equal(48_000, info.SampleRate);
        Assert.Equal(2, info.Channels);
        Assert.Equal(512, info.PeriodFrames);

        backend.Shutdown();
        Assert.False(backend.IsInitialized);

        // Re-initialize across host cycles.
        Assert.True(backend.Initialize());
        Assert.True(backend.IsInitialized);

        backend.Dispose();
        backend.Dispose();
        Assert.False(backend.IsInitialized);
        Assert.Throws<ObjectDisposedException>(() => backend.Initialize());
    }

    [Theory]
    [InlineData("tone_440hz.wav")]
    [InlineData("tone_440hz.ogg")]
    [InlineData("tone_440hz.mp3")]
    [InlineData("tone_440hz.flac")]
    public void DecodesAndRendersAllSupportedAudioFormats(string fixtureName)
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        Assert.False(manager.IsUsingNullBackend);

        using var resources = new AssemblyResourceProvider(
            typeof(MiniaudioBackendTests).Assembly,
            "kajarlabs.Framework.Tests.Audio.Fixtures");
        using var store = manager.GetTrackStore(resources);
        using var track = store.Get(fixtureName);

        Assert.NotNull(track);
        Assert.True(track.IsLoaded);
        Assert.True(track.Length > 100.0);

        var completedCount = 0;
        track.Completed += () => completedCount++;

        track.Start();
        Assert.True(track.IsRunning);

        var pcm = new float[2048 * 2];
        Assert.True(backend.ReadPcmFrames(pcm, out var framesRead));
        Assert.Equal(2048UL, framesRead);
        Assert.True(computeRms(pcm) > 0.05, $"Expected non-silent PCM for {fixtureName}.");
        Assert.True(track.CurrentTime > 0.0);

        // Seek back near start and verify cursor updates.
        Assert.True(track.Seek(10.0));
        Assert.InRange(track.CurrentTime, 0.0, 30.0);

        // Pump until end of track to verify Completed fires.
        for (var i = 0; i < 64 && track.IsRunning; i++)
        {
            Assert.True(backend.ReadPcmFrames(pcm, out _));
            manager.Update(10.0);
        }

        manager.Update(10.0);
        Assert.False(track.IsRunning);
        Assert.True(track.HasCompleted);
        Assert.Equal(1, completedCount);
    }

    [Fact]
    public void AudioBusHierarchyScalesRenderedPcmAmplitude()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        using var resources = new AssemblyResourceProvider(
            typeof(MiniaudioBackendTests).Assembly,
            "kajarlabs.Framework.Tests.Audio.Fixtures");
        using var store = manager.GetTrackStore(resources);
        using var track = store.Get("tone_440hz.wav")!;
        track.Looping = true;
        track.Start();

        var buffer = new float[2048 * 2];

        // Warm up resampler / fade-in and measure baseline amplitude at Master=1.0.
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        var fullRms = computeRms(buffer);
        Assert.True(fullRms > 0.1);

        // Lower Master bus volume to 0.25 and verify rendered amplitude scales accordingly.
        manager.Mixer.Master.Volume.Value = 0.25;
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        var quarterRms = computeRms(buffer);

        var ratio = quarterRms / fullRms;
        Assert.InRange(ratio, 0.15, 0.35);
    }

    [Fact]
    public void CustomPcmSourceResamplesFrom32kHzSupportsSeekAndFreesBridgeOnDispose()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        var sineSource = new SineWavePcmSource(sampleRate: 32_000, channels: 2, lengthInFrames: 32_000, frequencyHz: 440.0);
        var track = manager.CreateTrack(sineSource, "resampling-32k");

        Assert.Equal(1, backend.ActivePcmBridgeCount);
        Assert.Equal(1_000.0, track.Length, precision: 2);

        track.Start();
        var buffer = new float[2048 * 2];
        Assert.True(backend.ReadPcmFrames(buffer, out var framesRead));
        Assert.Equal(2048UL, framesRead);
        Assert.True(computeRms(buffer) > 0.1);
        Assert.True(sineSource.TotalFramesRead > 0);

        Assert.True(track.Seek(500.0));
        // miniaudio defers ma_sound seeks until the next mixing quantum pulls from the source.
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        Assert.Equal(16_000, sineSource.LastSeekFrame);
        Assert.True(track.CurrentTime >= 500.0);

        track.Dispose();
        Assert.Equal(0, backend.ActivePcmBridgeCount);
        Assert.True(sineSource.IsDisposed);
    }

    [Fact]
    public void ThrowingPcmSourceIsSafelyContainedAtNativeBoundary()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        using var throwingSource = new ThrowingPcmSource();
        using var track = manager.CreateTrack(throwingSource, "throwing-source");
        track.Start();

        var buffer = new float[512 * 2];
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        Assert.Equal(0.0, computeRms(buffer), precision: 6);
    }

    [Fact]
    public void SampleAndSampleChannelRenderPolyphonicPcmAndReapWhenFinished()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        using var resources = new AssemblyResourceProvider(
            typeof(MiniaudioBackendTests).Assembly,
            "kajarlabs.Framework.Tests.Audio.Fixtures");
        using var store = manager.GetSampleStore(resources);
        var sample = store.Get("tone_440hz")!;

        using var channelA = sample.Play();
        using var channelB = sample.Play();
        Assert.NotNull(channelA);
        Assert.NotNull(channelB);
        Assert.True(channelA.IsPlaying);
        Assert.True(channelB.IsPlaying);

        var buffer = new float[2048 * 2];
        Assert.True(backend.ReadPcmFrames(buffer, out _));
        Assert.True(computeRms(buffer) > 0.1);

        // Drain audio until both channels complete and AudioManager.Update reaps them.
        for (var i = 0; i < 64 && sample.ActiveChannelCount > 0; i++)
        {
            Assert.True(backend.ReadPcmFrames(buffer, out _));
            manager.Update(10.0);
        }

        Assert.Equal(0, sample.ActiveChannelCount);
    }

    [Fact]
    public void AudioClockSynchronizesWithNativeMiniaudioTrack()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new MiniaudioBackend(noDevice: true);
        using var manager = new AudioManager(audioThread, backend);
        manager.Initialize(enableHardwareAudio: true);

        using var resources = new AssemblyResourceProvider(
            typeof(MiniaudioBackendTests).Assembly,
            "kajarlabs.Framework.Tests.Audio.Fixtures");
        using var store = manager.GetTrackStore(resources);
        using var track = store.Get("tone_440hz.wav")!;
        track.Looping = true;

        var reference = new ManualClock(start: false);
        var clock = new AudioClock(track, reference);
        clock.Start();

        var quantumBuffer = new float[480 * 2]; // 10 ms at 48 kHz

        for (var i = 0; i < 10; i++)
        {
            Assert.True(backend.ReadPcmFrames(quantumBuffer, out _));
            reference.Advance(10.0);
            clock.ProcessFrame();
        }

        Assert.InRange(clock.CurrentTime, 85.0, 115.0);
        Assert.True(clock.SourceTime > 70.0);
    }

    private static double computeRms(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty)
            return 0.0;

        var sumSquares = 0.0;
        for (var i = 0; i < samples.Length; i++)
            sumSquares += samples[i] * (double)samples[i];

        return Math.Sqrt(sumSquares / samples.Length);
    }

    private sealed class SineWavePcmSource : IPcmAudioSource
    {
        private readonly double frequencyHz;
        private long cursor;

        public SineWavePcmSource(int sampleRate, int channels, long lengthInFrames, double frequencyHz)
        {
            SampleRate = sampleRate;
            ChannelCount = channels;
            LengthInFrames = lengthInFrames;
            this.frequencyHz = frequencyHz;
        }

        public int SampleRate { get; }

        public int ChannelCount { get; }

        public bool CanSeek => true;

        public long LengthInFrames { get; }

        public long TotalFramesRead { get; private set; }

        public long LastSeekFrame { get; private set; } = -1;

        public bool IsDisposed { get; private set; }

        public int ReadFrames(Span<float> destination)
        {
            var requested = destination.Length / ChannelCount;
            var toWrite = (int)Math.Min(requested, Math.Max(0, LengthInFrames - cursor));

            for (var f = 0; f < toWrite; f++)
            {
                var sample = MathF.Sin((float)(2.0 * Math.PI * frequencyHz * (cursor + f) / SampleRate)) * 0.5f;
                for (var c = 0; c < ChannelCount; c++)
                    destination[(f * ChannelCount) + c] = sample;
            }

            cursor += toWrite;
            TotalFramesRead += toWrite;
            return toWrite;
        }

        public bool Seek(long frameIndex)
        {
            if (frameIndex < 0 || frameIndex > LengthInFrames)
                return false;

            cursor = frameIndex;
            LastSeekFrame = frameIndex;
            return true;
        }

        public void Dispose()
            => IsDisposed = true;
    }

    private sealed class ThrowingPcmSource : IPcmAudioSource
    {
        public int SampleRate => 48_000;

        public int ChannelCount => 2;

        public bool CanSeek => false;

        public long LengthInFrames => -1;

        public int ReadFrames(Span<float> destination)
            => throw new InvalidOperationException("Simulated managed audio callback failure.");

        public bool Seek(long frameIndex) => false;

        public void Dispose()
        {
        }
    }
}
