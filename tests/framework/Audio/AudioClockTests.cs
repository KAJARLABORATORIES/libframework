using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Tests.Timing;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class AudioClockTests
{
    [Fact]
    public void InterpolatesMonotonicallyBetweenCoarseHardwareQuanta()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference);

        // Simulate 250 Hz game loop (4 ms frames) over a 50 Hz audio hardware cursor (20 ms quanta).
        for (var frame = 1; frame <= 25; frame++)
        {
            reference.Advance(4.0);

            if (frame % 5 == 0)
                hardwareSource.Advance(20.0);

            clock.ProcessFrame();

            Assert.Equal(frame * 4.0, clock.CurrentTime, precision: 6);
            Assert.Equal(4.0, clock.ElapsedFrameTime, precision: 6);
            Assert.Equal(0.0, clock.Drift, precision: 6);
        }
    }

    [Fact]
    public void IgnoresSubDeadbandJitterWithoutSlewing()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            DriftDeadband = 2.0,
        };

        reference.Advance(20.0);
        hardwareSource.Advance(21.5); // +1.5 ms jitter (within 2.0 ms deadband)
        clock.ProcessFrame();

        Assert.Equal(20.0, clock.CurrentTime, precision: 6);
        Assert.Equal(1.5, clock.Drift, precision: 6);

        // Next frame advances purely by reference delta without slewing.
        reference.Advance(4.0);
        clock.ProcessFrame();
        Assert.Equal(24.0, clock.CurrentTime, precision: 6);
        Assert.Equal(4.0, clock.ElapsedFrameTime, precision: 6);
    }

    [Fact]
    public void SlewsPositiveAndNegativeDriftMonotonically()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            DriftDeadband = 2.0,
            SnapThreshold = 50.0,
            DriftCorrectionRate = 0.25,
        };

        // Case 1: Hardware is +12 ms ahead of interpolated time -> clock gently speeds up (+25%).
        reference.Advance(20.0);
        hardwareSource.Advance(32.0); // drift = +12 ms
        clock.ProcessFrame();
        Assert.Equal(12.0, clock.Drift, precision: 6);
        Assert.Equal(25.0, clock.CurrentTime, precision: 6); // 20 + 20 * 0.25 = 25 (7 ms remaining)

        var previous = clock.CurrentTime;
        for (var i = 0; i < 7; i++)
        {
            reference.Advance(4.0);
            clock.ProcessFrame();
            Assert.True(clock.ElapsedFrameTime >= 0.0);
            Assert.True(clock.CurrentTime > previous);
            previous = clock.CurrentTime;
        }

        // After 7 frames of 4 ms (28 ms ref + 7 ms slew = 35 ms), total = 25 + 35 = 60 ms.
        Assert.Equal(60.0, clock.CurrentTime, precision: 6);

        // Case 2: Hardware is -12 ms behind interpolated time -> clock gently slows down (-25%) without going backward.
        reference.Advance(20.0); // predicted = 80 ms
        hardwareSource.Seek(68.0); // drift = -12 ms
        clock.ProcessFrame();
        Assert.Equal(-12.0, clock.Drift, precision: 6);
        Assert.Equal(75.0, clock.CurrentTime, precision: 6); // 60 + (20 - 5) = 75 (still strictly forward!)
        Assert.Equal(15.0, clock.ElapsedFrameTime, precision: 6);

        for (var i = 0; i < 7; i++)
        {
            reference.Advance(4.0);
            clock.ProcessFrame();
            Assert.True(clock.ElapsedFrameTime > 0.0); // 4 - 1 = +3 ms/frame -> never moves backward!
        }

        Assert.Equal(96.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void SnapsImmediatelyWhenDriftExceedsSnapThreshold()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            SnapThreshold = 50.0,
        };

        reference.Advance(10.0);
        hardwareSource.Advance(100.0); // drift = +90 ms > 50 ms
        clock.ProcessFrame();

        Assert.Equal(100.0, clock.CurrentTime, precision: 6);
        Assert.Equal(100.0, clock.ElapsedFrameTime, precision: 6);
        Assert.Equal(90.0, clock.Drift, precision: 6);

        // Subsequent frame continues smoothly from snapped position.
        reference.Advance(4.0);
        clock.ProcessFrame();
        Assert.Equal(104.0, clock.CurrentTime, precision: 6);
        Assert.Equal(4.0, clock.ElapsedFrameTime, precision: 6);
    }

    [Fact]
    public void SnapsCleanlyOnShortLoopWrap()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            SnapThreshold = 50.0,
        };

        reference.Advance(25.0);
        hardwareSource.Advance(25.0);
        clock.ProcessFrame();
        Assert.Equal(25.0, clock.CurrentTime, precision: 6);

        // Short 30 ms loop wraps back to 2 ms (delta = -23 ms < 50 ms snap threshold, but backward wrap!).
        reference.Advance(7.0);
        hardwareSource.Seek(2.0);
        clock.ProcessFrame();

        Assert.Equal(2.0, clock.CurrentTime, precision: 6);
        Assert.Equal(-23.0, clock.ElapsedFrameTime, precision: 6);

        reference.Advance(4.0);
        clock.ProcessFrame();
        Assert.Equal(6.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void HandlesStartStopSeekResetAndExternalSourceStop()
    {
        var hardwareSource = new ManualClock(start: false);
        var reference = new ManualClock(start: false);
        var clock = new AudioClock(hardwareSource, reference);

        Assert.False(clock.IsRunning);

        clock.Start();
        Assert.True(clock.IsRunning);
        Assert.True(hardwareSource.IsRunning);

        reference.Advance(50.0);
        hardwareSource.Advance(50.0);
        clock.ProcessFrame();
        Assert.Equal(50.0, clock.CurrentTime, precision: 6);

        // External pause/completion on source snaps cleanly to final source time.
        hardwareSource.Advance(10.0);
        hardwareSource.Stop();
        reference.Advance(20.0);
        clock.ProcessFrame();

        Assert.False(clock.IsRunning);
        Assert.Equal(60.0, clock.CurrentTime, precision: 6);
        Assert.Equal(10.0, clock.ElapsedFrameTime, precision: 6);

        // Seek while paused updates immediately.
        Assert.True(clock.Seek(250.0));
        Assert.Equal(250.0, clock.CurrentTime, precision: 6);
        Assert.Equal(250.0, hardwareSource.CurrentTime, precision: 6);
        Assert.False(clock.Seek(double.NaN));

        // Reset stops and zeroes time.
        clock.Start();
        clock.Reset();
        Assert.False(clock.IsRunning);
        Assert.Equal(0.0, clock.CurrentTime, precision: 6);
        Assert.Equal(0.0, clock.ElapsedFrameTime, precision: 6);
    }

    [Fact]
    public void ScalesInterpolationWithRateAndTracksExternalRateChanges()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            Rate = 1.5,
        };

        Assert.Equal(1.5, hardwareSource.Rate, precision: 6);
        Assert.Equal(1.5, reference.Rate, precision: 6);

        reference.Advance(10.0); // 10 * 1.5 = 15 ms
        clock.ProcessFrame();
        Assert.Equal(15.0, clock.CurrentTime, precision: 6);

        // External rate change on source syncs reference clock rate automatically on next ProcessFrame.
        hardwareSource.Rate = 0.5;
        clock.ProcessFrame();
        Assert.Equal(0.5, clock.Rate, precision: 6);
        Assert.Equal(0.5, reference.Rate, precision: 6);

        reference.Advance(20.0); // 20 * 0.5 = 10 ms
        clock.ProcessFrame();
        Assert.Equal(25.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void AppliesPositiveAndNegativeLatencyOffset()
    {
        var hardwareSource = new ManualClock(start: true, initialTime: 100.0);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            Offset = -15.0,
        };

        Assert.Equal(85.0, clock.CurrentTime, precision: 6);
        Assert.Equal(100.0, clock.SourceTime, precision: 6);

        reference.Advance(20.0);
        hardwareSource.Advance(20.0);
        clock.ProcessFrame();
        Assert.Equal(105.0, clock.CurrentTime, precision: 6);
        Assert.Equal(120.0, clock.SourceTime, precision: 6);

        // Seeking AudioClock translates position - Offset onto underlying source.
        Assert.True(clock.Seek(200.0));
        Assert.Equal(200.0, clock.CurrentTime, precision: 6);
        Assert.Equal(215.0, hardwareSource.CurrentTime, precision: 6);

        // Adjusting Offset live shifts CurrentTime immediately.
        clock.Offset = 25.0;
        Assert.Equal(240.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void ClampsInterpolationWhenSourceStallsAndResumesCleanly()
    {
        var hardwareSource = new ManualClock(start: true);
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(hardwareSource, reference)
        {
            StallThreshold = 100.0,
        };

        // Advance 80 ms without source updates (below stall threshold -> still interpolating).
        reference.Advance(80.0);
        clock.ProcessFrame();
        Assert.Equal(80.0, clock.CurrentTime, precision: 6);

        // Another 30 ms without source updates (total 110 ms >= 100 ms -> stalled, holds position).
        reference.Advance(30.0);
        clock.ProcessFrame();
        Assert.Equal(80.0, clock.CurrentTime, precision: 6);
        Assert.Equal(0.0, clock.ElapsedFrameTime, precision: 6);

        // Hardware resumes -> recovers immediately.
        reference.Advance(10.0);
        hardwareSource.Advance(10.0); // drift = 10 - 90 = -80 ms (> SnapThreshold) -> snaps to 10 ms
        clock.ProcessFrame();
        Assert.Equal(10.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void SupportsStandaloneModeAndChangeSource()
    {
        var reference = new ManualClock(start: false);
        var clock = new AudioClock(source: null, reference);

        Assert.Null(clock.Source);
        Assert.False(clock.IsRunning);

        clock.Start();
        reference.Advance(40.0);
        clock.ProcessFrame();
        Assert.Equal(40.0, clock.CurrentTime, precision: 6);
        Assert.Equal(40.0, clock.ElapsedFrameTime, precision: 6);

        var trackClock = new ManualClock(start: true, initialTime: 500.0);
        clock.ChangeSource(trackClock);

        Assert.Same(trackClock, clock.Source);
        Assert.True(clock.IsRunning);
        Assert.Equal(500.0, clock.CurrentTime, precision: 6);
        Assert.Equal(0.0, clock.ElapsedFrameTime, precision: 6);

        clock.ChangeSource(null);
        Assert.Null(clock.Source);
    }

    [Fact]
    public void SynchronizesDeterministicallyWithNullAudioBackendTrack()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var source = new SilentPcmSource(sampleRate: 1_000, channels: 2, lengthInFrames: 1_000);
        using var track = manager.CreateTrack(source, "sync-bgm");
        track.Looping = true;
        track.RestartPoint = 250.0;

        var reference = new ManualClock(start: false);
        var clock = new AudioClock(track, reference);

        clock.Start();
        Assert.True(track.IsRunning);
        Assert.True(clock.IsRunning);

        // Advance both virtual audio backend (10 ms control ticks) and reference clock (5 ms frames).
        for (var i = 0; i < 20; i++)
        {
            reference.Advance(5.0);

            if (i % 2 == 1)
                manager.Update(10.0);

            clock.ProcessFrame();
        }

        Assert.Equal(100.0, clock.CurrentTime, precision: 6);
        Assert.Equal(100.0, track.CurrentTime, precision: 6);

        // Seek near end, let track wrap to RestartPoint = 250 ms, verify AudioClock snaps to 250 ms.
        Assert.True(clock.Seek(950.0));
        reference.Advance(60.0);
        manager.Update(60.0); // hits 1000 ms -> PollBackendState restarts at 250 ms
        clock.ProcessFrame();

        Assert.Equal(250.0, clock.CurrentTime, precision: 6);
    }

    [Fact]
    public void ProcessFrameAllocatesZeroBytesOnHotPath()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var source = new SilentPcmSource(sampleRate: 48_000, channels: 2, lengthInFrames: 480_000);
        using var track = manager.CreateTrack(source, "alloc-check");
        var reference = new ManualClock(start: true);
        var clock = new AudioClock(track, reference);
        clock.Start();

        // Warm up JIT/tiering and caches.
        for (var i = 0; i < 16; i++)
        {
            reference.Advance(4.0);
            if (i % 4 == 0)
                manager.Update(16.0);

            clock.ProcessFrame();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 200; i++)
        {
            reference.Advance(4.0);
            if (i % 4 == 0)
                manager.Update(16.0);

            clock.ProcessFrame();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void ValidatesConfigurationParameters()
    {
        var clock = new AudioClock();

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Rate = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Offset = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.DriftDeadband = -1.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.DriftDeadband = 100.0); // > default SnapThreshold (50)
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SnapThreshold = 1.0); // < default DriftDeadband (2)
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.DriftCorrectionRate = 0.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.DriftCorrectionRate = 1.5);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.StallThreshold = -5.0);
    }

    private sealed class SilentPcmSource : IPcmAudioSource
    {
        private long cursor;

        public SilentPcmSource(int sampleRate, int channels, long lengthInFrames)
        {
            SampleRate = sampleRate;
            ChannelCount = channels;
            LengthInFrames = lengthInFrames;
        }

        public int SampleRate { get; }

        public int ChannelCount { get; }

        public bool CanSeek => true;

        public long LengthInFrames { get; }

        public int ReadFrames(Span<float> destination)
        {
            var requested = destination.Length / ChannelCount;
            var toWrite = (int)Math.Min(requested, Math.Max(0, LengthInFrames - cursor));
            destination[..(toWrite * ChannelCount)].Clear();
            cursor += toWrite;
            return toWrite;
        }

        public bool Seek(long frameIndex)
        {
            if (frameIndex < 0 || frameIndex > LengthInFrames)
                return false;

            cursor = frameIndex;
            return true;
        }

        public void Dispose()
        {
        }
    }
}
