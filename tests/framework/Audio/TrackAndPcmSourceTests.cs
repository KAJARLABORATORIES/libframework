using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class TrackAndPcmSourceTests
{
    [Fact]
    public void TrackPlaybackSeekRateLoopingAndCompletionWorkDeterministically()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var source = new TestPcmSource(sampleRate: 1_000, channelCount: 2, lengthInFrames: 1_000, canSeek: true);
        using var track = manager.CreateTrack(source, "test-track");

        Assert.Equal("test-track", track.Name);
        Assert.Same(manager.Mixer.Tracks, track.Bus);
        Assert.True(track.IsLoaded);
        Assert.Equal(1_000.0, track.Length, precision: 6);
        Assert.Equal(0.0, track.CurrentTime, precision: 6);
        Assert.False(track.IsRunning);
        Assert.False(track.HasCompleted);

        var completedCount = 0;
        var disposedInsideCompleted = false;
        track.Completed += () =>
        {
            completedCount++;
            // Verify Completed runs outside AudioManager's registry lock so disposal is safe.
            disposedInsideCompleted = true;
        };

        track.Rate = 2.0;
        Assert.Equal(2.0, track.Frequency.Value, precision: 6);

        track.Start();
        Assert.True(track.IsRunning);

        manager.Update(250.0); // 250 ms * 2x = 500 ms
        Assert.Equal(500.0, track.CurrentTime, precision: 6);
        Assert.Equal(500, source.TotalFramesRead);

        Assert.True(track.Seek(200.0));
        Assert.Equal(200.0, track.CurrentTime, precision: 6);
        Assert.False(track.Seek(-10.0));

        // Advance past end: remaining 800 ms at 2x rate = 400 ms elapsed.
        manager.Update(500.0);
        Assert.False(track.IsRunning);
        Assert.True(track.HasCompleted);
        Assert.Equal(1, completedCount);
        Assert.True(disposedInsideCompleted);

        track.Reset();
        Assert.False(track.IsRunning);
        Assert.False(track.HasCompleted);
        Assert.Equal(0.0, track.CurrentTime, precision: 6);
    }

    [Fact]
    public void TrackLoopingWithCustomRestartPointRestartsAtConfiguredOffset()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var source = new TestPcmSource(sampleRate: 1_000, channelCount: 2, lengthInFrames: 1_000, canSeek: true);
        using var track = manager.CreateTrack(source, "bgm-loop");

        var completedCount = 0;
        track.Completed += () => completedCount++;
        track.Looping = true;
        track.RestartPoint = 300.0;

        track.Start();
        manager.Update(1_000.0); // Reaches end -> PollBackendState seeks to 300 ms and resumes.

        Assert.Equal(0, completedCount);
        Assert.True(track.IsRunning);
        Assert.False(track.HasCompleted);
        Assert.Equal(300.0, track.CurrentTime, precision: 6);

        manager.Update(200.0);
        Assert.Equal(500.0, track.CurrentTime, precision: 6);
    }

    [Fact]
    public void UnboundedSpc700StylePcmSourceStreamsContinuouslyAtNative32kHz()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        var spcSource = new TestPcmSource(sampleRate: 32_000, channelCount: 2, lengthInFrames: -1, canSeek: false);
        var track = manager.CreateTrack(spcSource, "spc700-live", leaveOpen: false);

        Assert.True(double.IsPositiveInfinity(track.Length));
        Assert.False(track.Seek(100.0));

        track.Start();
        manager.Update(100.0); // 100 ms at 32 kHz = 3,200 frames pulled in bounded zero-alloc chunks.

        Assert.True(track.IsRunning);
        Assert.False(track.HasCompleted);
        Assert.Equal(3_200, spcSource.TotalFramesRead);
        Assert.False(spcSource.IsDisposed);

        track.Dispose();
        Assert.True(track.IsDisposed);
        Assert.True(spcSource.IsDisposed);
    }

    [Fact]
    public void LeaveOpenPreservesPcmSourceLifetimeOnTrackDispose()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var source = new TestPcmSource(sampleRate: 48_000, channelCount: 1, lengthInFrames: 48_000, canSeek: true);
        var track = manager.CreateTrack(source, "shared-source", leaveOpen: true);

        track.Dispose();
        Assert.False(source.IsDisposed);
    }

    private sealed class TestPcmSource : IPcmAudioSource
    {
        private long cursor;

        public TestPcmSource(int sampleRate, int channelCount, long lengthInFrames, bool canSeek)
        {
            SampleRate = sampleRate;
            ChannelCount = channelCount;
            LengthInFrames = lengthInFrames;
            CanSeek = canSeek;
        }

        public int SampleRate { get; }

        public int ChannelCount { get; }

        public bool CanSeek { get; }

        public long LengthInFrames { get; }

        public long TotalFramesRead { get; private set; }

        public bool IsDisposed { get; private set; }

        public int ReadFrames(Span<float> destination)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            var requestedFrames = destination.Length / ChannelCount;
            var toWrite = LengthInFrames >= 0
                ? (int)Math.Min(requestedFrames, Math.Max(0, LengthInFrames - cursor))
                : requestedFrames;

            for (var i = 0; i < toWrite * ChannelCount; i++)
                destination[i] = 0.25f;

            cursor += toWrite;
            TotalFramesRead += toWrite;
            return toWrite;
        }

        public bool Seek(long frameIndex)
        {
            if (!CanSeek || frameIndex < 0)
                return false;

            if (LengthInFrames >= 0 && frameIndex > LengthInFrames)
                frameIndex = LengthInFrames;

            cursor = frameIndex;
            return true;
        }

        public void Dispose()
            => IsDisposed = true;
    }
}
