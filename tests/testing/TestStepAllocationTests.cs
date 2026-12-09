namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestStepAllocationTests
{
    [Fact]
    public void SteadyStateUntilAndWaitPollingWithTestSceneClockAllocatesZeroBytes()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner();
        var done = false;

        runner.AddStep(new WaitFramesTestStep("wait 200", 200));
        runner.AddStep(new UntilTestStep("until done", () => done, timeoutMs: 60_000.0, maxFrames: 500));
        runner.AddStep(new WaitTimeTestStep("wait time 500ms", 500.0));
        runner.RunAll();

        // Warm up JIT for WaitFrames, Until, and WaitTime paths.
        for (var i = 0; i < 4; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        // Measure steady-state polling inside WaitFrames.
        var allocWaitStart = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 100; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        var allocWaitEnd = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, allocWaitEnd - allocWaitStart);

        // Advance to UntilStep and warm it up for 2 frames.
        for (var i = 0; i < 100; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        Assert.Equal(StepStatus.Running, runner.Steps[1].Status);

        var allocUntilStart = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 100; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        var allocUntilEnd = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, allocUntilEnd - allocUntilStart);

        // Complete UntilStep and measure WaitTime steady-state polling.
        done = true;
        clock.ProcessFrame();
        runner.Update(clock);

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(StepStatus.Running, runner.Steps[2].Status);

        var allocTimeStart = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 20; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        var allocTimeEnd = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, allocTimeEnd - allocTimeStart);
    }
}
