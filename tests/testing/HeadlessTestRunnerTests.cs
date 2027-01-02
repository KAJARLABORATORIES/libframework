using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Tests;

[Collection("SDL")]
public sealed partial class HeadlessTestRunnerTests
{
    [Fact]
    public void SingleRunnerRunsPassingSceneDeterministically()
    {
        var result = HeadlessTestSceneRunner.Run<PassingCounterScene>();

        Assert.True(result.Succeeded);
        Assert.Equal(StepRunnerState.Completed, result.FinalState);
        Assert.Equal(3, result.TotalSteps);
        Assert.Equal(3, result.PassedSteps);
        Assert.Equal(1, result.TearDownStepsTotal);
        Assert.Equal(1, result.TearDownStepsPassed);
        Assert.True(result.ElapsedFrames >= 3);
        Assert.Contains("passed", result.FormatDiagnosticMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void SingleRunnerThrowsTestSceneFailureExceptionWithDiagnosticContextAndTearDown()
    {
        TearDownTracker.Reset();

        var ex = Assert.Throws<TestSceneFailureException>(
            static () => HeadlessTestSceneRunner.Run<FailingAssertScene>());

        Assert.True(TearDownTracker.Ran);
        Assert.False(ex.Result.Succeeded);
        Assert.Equal(StepRunnerState.Failed, ex.Result.FinalState);
        Assert.Equal(1, ex.Result.FailedStepIndex);
        Assert.Equal("failing assertion", ex.Result.FailedStepDescription);
        Assert.IsType<TestAssertionException>(ex.InnerException);

        var formatted = ex.Result.FormatDiagnosticMessage();
        Assert.Contains("FailingAssertScene", formatted, StringComparison.Ordinal);
        Assert.Contains("Failed step #2: \"failing assertion\"", formatted, StringComparison.Ordinal);
        Assert.Contains("boom assertion", formatted, StringComparison.Ordinal);
        Assert.Contains("Teardown: 1/1", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void SingleRunnerRespectsGlobalSceneTimeoutAndUntilStepTimeout()
    {
        var untilResult = HeadlessTestSceneRunner.TryRun<UntilFrameTimeoutScene>();
        Assert.False(untilResult.Succeeded);
        Assert.IsType<TestAssertionException>(untilResult.FailureException);
        Assert.Contains("3 frames", untilResult.FailureException.Message, StringComparison.Ordinal);

        var globalResult = HeadlessTestSceneRunner.TryRun<NeverEndingWaitScene>(
            new HeadlessTestOptions { SceneTimeoutMs = 50.0, FrameDeltaMs = 16.0 });

        Assert.False(globalResult.Succeeded);
        Assert.IsType<TestAssertionException>(globalResult.FailureException);
        Assert.Contains("global scene timeout", globalResult.FailureException.Message, StringComparison.Ordinal);
        Assert.Equal("never finishes", globalResult.FailedStepDescription);
    }

    [Fact]
    public void ReusableHostRunsMultipleScenesWithStrictStateIsolationAndAutoRecovery()
    {
        using var host = new HeadlessTestHost();

        // 1. First scene mutates clipboard and grabs focus on root InputManager.
        var first = host.Run<DirtyClipboardAndFocusScene>();
        Assert.True(first.Succeeded);

        // 2. Second scene must observe a clean clipboard, zero stale children, and no focused drawable.
        var second = host.Run<VerifyCleanHostStateScene>();
        Assert.True(second.Succeeded);

        // 3. Third scene throws an unhandled exception in Update(), crashing the underlying GameHost.
        var crashed = host.TryRun<UnhandledUpdateCrashScene>();
        Assert.False(crashed.Succeeded);
        var crashEx = Assert.IsType<InvalidOperationException>(crashed.FailureException);
        Assert.Equal("unhandled update crash", crashEx.Message);

        // 4. Fourth scene verifies HeadlessTestHost automatically recovered with a fresh host.
        var recovered = host.Run<PassingCounterScene>();
        Assert.True(recovered.Succeeded);
    }

    [Fact]
    public void ScenarioOverloadsRunEachScenarioIsolatedWithSetUpAndTearDownAndFormatFailureDiagnostics()
    {
        var descriptor = new TestSceneDescriptor(
            "Calculator",
            "Math",
            static () => new MultiScenarioHeadlessScene(),
            description: null,
            scenarios:
            [
                new TestScenarioDescriptor("Add five", nameof(MultiScenarioHeadlessScene.AddFive), static s => ((MultiScenarioHeadlessScene)s).AddFive()),
                new TestScenarioDescriptor("Failing check", nameof(MultiScenarioHeadlessScene.FailingCheck), static s => ((MultiScenarioHeadlessScene)s).FailingCheck()),
            ]);

        var passResult = HeadlessTestSceneRunner.Run(descriptor, descriptor.Scenarios[0]);
        Assert.True(passResult.Succeeded);
        Assert.Equal("Math/Calculator :: Add five", passResult.SceneName);
        Assert.Equal(3, passResult.PassedSteps);
        Assert.Equal(1, passResult.TearDownStepsPassed);

        using var host = new HeadlessTestHost();
        var hostPass = host.Run(descriptor, descriptor.Scenarios[0]);
        Assert.True(hostPass.Succeeded);

        var failResult = host.TryRun(descriptor, descriptor.Scenarios[1]);
        Assert.False(failResult.Succeeded);
        Assert.Equal("Math/Calculator :: Failing check", failResult.SceneName);
        Assert.Equal(1, failResult.TearDownStepsPassed);
        Assert.Contains("Math/Calculator :: Failing check", failResult.FormatDiagnosticMessage(), StringComparison.Ordinal);
    }

    private static class TearDownTracker
    {
        public static bool Ran { get; set; }

        public static void Reset() => Ran = false;
    }

    private sealed partial class PassingCounterScene : TestScene
    {
        private int count;

        public PassingCounterScene()
        {
            AddStep("increment", () => count++);
            AddWaitStep("wait 1 frame", 1);
            AddAssert("count is 1", () => count == 1);
            AddTearDownStep("cleanup", () => count = 0);
        }
    }

    private sealed partial class FailingAssertScene : TestScene
    {
        public FailingAssertScene()
        {
            AddStep("setup", static () => { });
            AddAssert("failing assertion", static () => false, "boom assertion");
            AddStep("never reached", static () => { });
            AddTearDownStep("always runs", static () => TearDownTracker.Ran = true);
        }
    }

    private sealed partial class UntilFrameTimeoutScene : TestScene
    {
        public UntilFrameTimeoutScene()
        {
            AddUntilStep("never true", static () => false, maxFrames: 3);
        }
    }

    private sealed partial class NeverEndingWaitScene : TestScene
    {
        public NeverEndingWaitScene()
        {
            AddUntilStep("never finishes", static () => false, timeoutMs: 60_000.0);
        }
    }

    private sealed partial class DirtyClipboardAndFocusScene : TestScene
    {
        [Resolved]
        private IClipboard clipboard { get; set; } = null!;

        [Resolved]
        private InputManager rootInputManager { get; set; } = null!;

        public DirtyClipboardAndFocusScene()
        {
            AddStep("dirty clipboard and focus", () =>
            {
                clipboard.SetText("leaked-secret");
                var focusable = new FocusableStub();
                Add(focusable);
                rootInputManager.ChangeFocus(focusable);
                TestAssert.True(focusable.HasFocus);
            });
        }
    }

    private sealed partial class VerifyCleanHostStateScene : TestScene
    {
        [Resolved]
        private IClipboard clipboard { get; set; } = null!;

        [Resolved]
        private InputManager rootInputManager { get; set; } = null!;

        public VerifyCleanHostStateScene()
        {
            AddAssert("host state was reset between runs", () =>
            {
                TestAssert.Equal(string.Empty, clipboard.GetText());
                TestAssert.Null(rootInputManager.FocusedDrawable);
                TestAssert.Equal(InputState.EMPTY, rootInputManager.CurrentState);
            });
        }
    }

    private sealed partial class UnhandledUpdateCrashScene : TestScene
    {
        protected override void Update()
        {
            throw new InvalidOperationException("unhandled update crash");
        }
    }

    private sealed partial class MultiScenarioHeadlessScene : TestScene
    {
        private int value;

        protected override void SetUpSteps()
        {
            AddStep("setup base value", () => value = 10);
            AddTearDownStep("reset value", () => value = 0);
        }

        public void AddFive()
        {
            AddStep("add five", () => value += 5);
            AddAssert("value is 15", () => TestAssert.Equal(15, value));
        }

        public void FailingCheck()
        {
            AddAssert("value is 999", () => TestAssert.Equal(999, value));
        }
    }

    private sealed class FocusableStub : Drawable
    {
        public override bool AcceptsFocus => true;
    }
}
