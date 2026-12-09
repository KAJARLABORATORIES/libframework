namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestStepRunnerTests
{
    [Fact]
    public void RunsStepsOnePerFrameInOrderAndTransitionsToCompletedAfterTearDown()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner();
        var log = new List<string>();
        var states = new List<StepRunnerState>();
        var stepEvents = new List<StepStateChangedEvent>();

        runner.StateChanged += states.Add;
        runner.StepStateChanged += stepEvents.Add;

        runner.AddStep(new ActionTestStep("first", () => log.Add("1")));
        runner.AddStep(new ActionTestStep("second", () => log.Add("2")));
        runner.AddStep(new AssertTestStep("count is 2", () => log.Count == 2, null));
        runner.AddTearDownStep(new ActionTestStep("cleanup", () => log.Add("teardown"), TestStepKind.TearDown));

        runner.RunAll();
        Assert.Equal(StepRunnerState.Running, runner.State);

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(["1"], log);
        Assert.Equal(StepStatus.Passed, runner.Steps[0].Status);
        Assert.Equal(StepStatus.Pending, runner.Steps[1].Status);

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(["1", "2"], log);
        Assert.Equal(StepStatus.Passed, runner.Steps[1].Status);

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(["1", "2", "teardown"], log);
        Assert.Equal(StepRunnerState.Completed, runner.State);
        Assert.Equal(StepStatus.Passed, runner.TearDownSteps[0].Status);
        Assert.Equal([StepRunnerState.Running, StepRunnerState.Completed], states);
        Assert.True(stepEvents.Count >= 6);
    }

    [Fact]
    public void UntilStepWaitsUntilConditionBecomesTrueAndTimesOutByFramesOrTime()
    {
        var timeProvider = new FakeTimeProvider();
        var clock = new TestSceneClock(timeProvider) { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner(timeProvider);

        var counter = 0;
        runner.AddStep(new UntilTestStep("counter reaches 3", () => ++counter >= 3, timeoutMs: null, maxFrames: 5));
        runner.RunAll();

        for (var i = 0; i < 3; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        Assert.Equal(StepRunnerState.Completed, runner.State);
        Assert.Equal(3, counter);

        // Timeout by maxFrames.
        var frameTimeoutRunner = new TestStepRunner(timeProvider);
        frameTimeoutRunner.AddStep(new UntilTestStep("never", static () => false, timeoutMs: null, maxFrames: 3));
        frameTimeoutRunner.RunAll();

        for (var i = 0; i < 3; i++)
            frameTimeoutRunner.Update(clock);

        Assert.Equal(StepRunnerState.Failed, frameTimeoutRunner.State);
        var frameEx = Assert.IsType<TestAssertionException>(frameTimeoutRunner.FailureException);
        Assert.Contains("3 frames", frameEx.Message, StringComparison.Ordinal);

        // Timeout by wall clock duration.
        var wallTimeoutRunner = new TestStepRunner(timeProvider);
        wallTimeoutRunner.AddStep(new UntilTestStep("never wall", static () => false, timeoutMs: 250.0, maxFrames: null));
        wallTimeoutRunner.RunAll();

        wallTimeoutRunner.Update(clock);
        Assert.Equal(StepRunnerState.Running, wallTimeoutRunner.State);

        timeProvider.AdvanceMilliseconds(260.0);
        wallTimeoutRunner.Update(clock);

        Assert.Equal(StepRunnerState.Failed, wallTimeoutRunner.State);
        var wallEx = Assert.IsType<TestAssertionException>(wallTimeoutRunner.FailureException);
        Assert.Contains("never wall", wallEx.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WaitFramesWaitTimeAndRepeatStepsBehaveDeterministically()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 10.0 };
        var runner = new TestStepRunner();
        var repeats = 0;

        runner.AddStep(new WaitFramesTestStep("wait 2 frames", 2));
        runner.AddStep(new WaitTimeTestStep("wait 25ms", 25.0));
        runner.AddStep(new RepeatTestStep("repeat 3x", () => repeats++, 3));
        runner.RunAll();

        // WaitFrames(2): frames 1, 2 -> completes on frame 2.
        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(StepStatus.Running, runner.Steps[0].Status);

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(StepStatus.Passed, runner.Steps[0].Status);

        // WaitTime(25ms): startTime captured at t=30; completes once CurrentTime >= 55 (frames 3, 4, 5, 6 -> t=30,40,50,60).
        for (var i = 0; i < 3; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
            Assert.Equal(StepStatus.Running, runner.Steps[1].Status);
        }

        clock.ProcessFrame();
        runner.Update(clock);
        Assert.Equal(StepStatus.Passed, runner.Steps[1].Status);

        // Repeat(3): 3 frames -> completes on 3rd.
        for (var i = 0; i < 3; i++)
        {
            clock.ProcessFrame();
            runner.Update(clock);
        }

        Assert.Equal(3, repeats);
        Assert.Equal(StepRunnerState.Completed, runner.State);
    }

    [Fact]
    public void FailureSkipsRemainingMainStepsAlwaysRunsTearDownAndPreservesPrimaryException()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner();
        var tearDownRan = false;
        var skippedStepRan = false;

        runner.AddStep(new AssertTestStep("boom", static () => false, "primary failure"));
        runner.AddStep(new ActionTestStep("never runs", () => skippedStepRan = true));
        runner.AddTearDownStep(new ActionTestStep("teardown fails too", () =>
        {
            tearDownRan = true;
            throw new InvalidOperationException("secondary teardown error");
        }, TestStepKind.TearDown));

        runner.RunAll();
        runner.Update(clock);

        Assert.True(tearDownRan);
        Assert.False(skippedStepRan);
        Assert.Equal(StepRunnerState.Failed, runner.State);
        Assert.Equal(0, runner.FailedStepIndex);
        Assert.Same(runner.Steps[0], runner.FailedStep);
        Assert.Equal(StepStatus.Failed, runner.Steps[0].Status);
        Assert.Equal(StepStatus.Skipped, runner.Steps[1].Status);
        Assert.Equal(StepStatus.Failed, runner.TearDownSteps[0].Status);

        var primary = Assert.IsType<TestAssertionException>(runner.FailureException);
        Assert.Equal("primary failure", primary.Message);

        var secondary = Assert.IsType<InvalidOperationException>(runner.TearDownException);
        Assert.Equal("secondary teardown error", secondary.Message);
    }

    [Fact]
    public void RunNextStepRunToStepAndResetControlExecutionFlow()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner();
        var count = 0;

        runner.AddStep(new ActionTestStep("s0", () => count++));
        runner.AddStep(new ActionTestStep("s1", () => count++));
        runner.AddStep(new ActionTestStep("s2", () => count++));

        runner.RunNextStep();
        runner.Update(clock);
        Assert.Equal(1, count);
        Assert.Equal(StepRunnerState.Paused, runner.State);
        Assert.Equal(StepStatus.Passed, runner.Steps[0].Status);
        Assert.Equal(StepStatus.Pending, runner.Steps[1].Status);

        runner.RunToStep(2);
        runner.Update(clock);
        Assert.Equal(2, count);
        Assert.Equal(StepRunnerState.Running, runner.State);

        runner.Update(clock);
        Assert.Equal(3, count);
        Assert.Equal(StepRunnerState.Completed, runner.State);

        runner.Reset();
        Assert.Equal(StepRunnerState.Idle, runner.State);
        Assert.Equal(-1, runner.CurrentStepIndex);
        Assert.Equal(0, runner.ElapsedFrames);
        Assert.All(runner.Steps, static step => Assert.Equal(StepStatus.Pending, step.Status));
    }

    [Fact]
    public void ToggleAndSliderStepsUpdateTypedValuesClampAndNotifyListeners()
    {
        var clock = new TestSceneClock { FixedFrameDeltaMs = 16.0 };
        var runner = new TestStepRunner();

        var latestToggle = false;
        var toggleEvents = 0;
        var toggleStep = new ToggleTestStep("enable feature", v => latestToggle = v, initialValue: true);
        toggleStep.ValueChanged += _ => toggleEvents++;

        var latestInt = 0;
        var intStep = new SliderTestStep<int>("count", 0, 10, 4, v => latestInt = v);

        var latestFloat = 0f;
        var floatStep = new SliderTestStep<float>("alpha", 0f, 1f, 0.25f, v => latestFloat = v);

        runner.AddStep(toggleStep);
        runner.AddStep(intStep);
        runner.AddStep(floatStep);

        runner.RunAll();
        runner.Update(clock);
        runner.Update(clock);
        runner.Update(clock);

        Assert.Equal(StepRunnerState.Completed, runner.State);
        Assert.True(latestToggle);
        Assert.Equal(1, toggleEvents);
        Assert.Equal(4, latestInt);
        Assert.Equal(0.25f, latestFloat, 4);

        toggleStep.SetValue(false);
        Assert.False(toggleStep.Value);
        Assert.False(latestToggle);

        intStep.SetNormalizedValue(0.54);
        Assert.Equal(5, latestInt);
        Assert.Equal("5", intStep.FormattedValue);

        intStep.StepBy(100);
        Assert.Equal(10, latestInt);
        Assert.Equal(1.0, intStep.NormalizedValue, 6);

        floatStep.SetNormalizedValue(0.75);
        Assert.Equal(0.75f, latestFloat, 4);
        Assert.Equal("0.75", floatStep.FormattedValue);

        runner.Reset();
        Assert.True(toggleStep.Value);
        Assert.Equal(4.0, intStep.ValueAsDouble, 6);
        Assert.Equal(0.25, floatStep.ValueAsDouble, 4);
    }
}
