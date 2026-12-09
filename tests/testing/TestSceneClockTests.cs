namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestSceneClockTests
{
    [Fact]
    public void ProcessFrameAdvancesFromSourceScaledByRateAndClampedByMaxDelta()
    {
        var source = new ManualSourceClock { CurrentTime = 100.0 };
        var clock = new TestSceneClock(source, start: true)
        {
            MaxFrameDeltaMs = 50.0,
            Rate = 2.0,
        };

        source.CurrentTime = 120.0;
        clock.ProcessFrame();
        Assert.Equal(40.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(40.0, clock.CurrentTime, 6);

        // Large jump (200ms) is clamped to MaxFrameDeltaMs (50ms) before multiplying by Rate (2x).
        source.CurrentTime = 320.0;
        clock.ProcessFrame();
        Assert.Equal(100.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(140.0, clock.CurrentTime, 6);
    }

    [Fact]
    public void FixedFrameDeltaAdvancesDeterministicallyIndependentOfWallTime()
    {
        var timeProvider = new FakeTimeProvider();
        var clock = new TestSceneClock(timeProvider, start: true)
        {
            FixedFrameDeltaMs = 16.0,
            Rate = 1.5,
        };

        timeProvider.AdvanceMilliseconds(500.0);
        clock.ProcessFrame();

        Assert.Equal(24.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(24.0, clock.CurrentTime, 6);
    }

    [Fact]
    public void StopStartSeekResetStepAndQueueStepWorkDeterministically()
    {
        var source = new ManualSourceClock { CurrentTime = 0.0 };
        var clock = new TestSceneClock(source, start: true);

        source.CurrentTime = 10.0;
        clock.ProcessFrame();
        Assert.Equal(10.0, clock.CurrentTime, 6);

        // Pausing ignores source progression and rebaselines on resume.
        clock.Stop();
        source.CurrentTime = 500.0;
        clock.ProcessFrame();
        Assert.Equal(0.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(10.0, clock.CurrentTime, 6);

        // Immediate Step advances even while paused.
        clock.Step(16.0);
        Assert.Equal(16.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(26.0, clock.CurrentTime, 6);

        // QueueStep applies once on the next ProcessFrame while paused.
        clock.QueueStep(8.0);
        clock.ProcessFrame();
        Assert.Equal(8.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(34.0, clock.CurrentTime, 6);

        clock.ProcessFrame();
        Assert.Equal(0.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(34.0, clock.CurrentTime, 6);

        // Resuming from pause does not jump by the paused interval.
        clock.Start();
        source.CurrentTime = 515.0;
        clock.ProcessFrame();
        Assert.Equal(15.0, clock.ElapsedFrameTime, 6);
        Assert.Equal(49.0, clock.CurrentTime, 6);

        Assert.True(clock.Seek(200.0));
        Assert.Equal(200.0, clock.CurrentTime, 6);
        Assert.Equal(0.0, clock.ElapsedFrameTime, 6);
        Assert.False(clock.Seek(double.NaN));

        clock.Reset();
        Assert.False(clock.IsRunning);
        Assert.Equal(0.0, clock.CurrentTime, 6);
        Assert.Equal(0.0, clock.ElapsedFrameTime, 6);
    }

    [Fact]
    public void InvalidArgumentsThrowArgumentOutOfRangeException()
    {
        var clock = new TestSceneClock();

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Rate = -0.1);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Rate = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.MaxFrameDeltaMs = -1.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.FixedFrameDeltaMs = -5.0);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Step(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.QueueStep(double.NaN));
    }
}
