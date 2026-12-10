using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Xunit.Tests;

[Collection(HeadlessTestCollections.NAME)]
public sealed partial class TestSceneXunitAdapterTests : TestSceneTestBase
{
    public TestSceneXunitAdapterTests(HeadlessTestHostFixture fixture, ITestOutputHelper output)
        : base(fixture, output)
    {
    }

    protected override HeadlessTestOptions DefaultOptions { get; } = new()
    {
        FrameDeltaMs = 16.0,
        ViewportWidth = 1024,
        ViewportHeight = 600,
    };

    [Fact]
    public void RunTestSceneExecutesPassingTestSceneAndManualInputTestSceneWithoutXunitReferences()
    {
        var sceneResult = RunTestScene<RunnerAgnosticCounterScene>();
        Assert.True(sceneResult.Succeeded);
        Assert.Equal(3, sceneResult.PassedSteps);

        var inputResult = RunTestScene<RunnerAgnosticManualClickScene>();
        Assert.True(inputResult.Succeeded);
        Assert.Equal(3, inputResult.PassedSteps);
    }

    [Fact]
    public void RunTestSceneTranslatesAssertUntilStepAndLoadExceptionsWithFullDiagnostics()
    {
        TearDownFlag.Reset();
        var assertEx = Assert.Throws<TestSceneFailureException>(() => RunTestScene<FailingAssertTestScene>());
        Assert.True(TearDownFlag.Executed);
        Assert.IsType<TestAssertionException>(assertEx.InnerException);
        Assert.Contains("Failed step #2: \"check value\"", assertEx.Message, StringComparison.Ordinal);
        Assert.Contains("value mismatch", assertEx.Message, StringComparison.Ordinal);
        Assert.Contains("Teardown: 1/1", assertEx.Message, StringComparison.Ordinal);

        var untilEx = Assert.Throws<TestSceneFailureException>(() => RunTestScene<TimingOutUntilTestScene>());
        Assert.IsType<TestAssertionException>(untilEx.InnerException);
        Assert.Contains("3 frames", untilEx.Message, StringComparison.Ordinal);

        var crashResult = TryRunTestScene<LoadExceptionTestScene>();
        Assert.False(crashResult.Succeeded);
        var loadEx = Assert.IsType<InvalidOperationException>(crashResult.FailureException);
        Assert.Equal("load failure", loadEx.Message);

        var stepCrashEx = Assert.Throws<TestSceneFailureException>(() => RunTestScene<StepExceptionWithTearDownErrorScene>());
        var primaryEx = Assert.IsType<InvalidOperationException>(stepCrashEx.InnerException);
        Assert.Equal("primary step error", primaryEx.Message);
        Assert.Contains("Secondary teardown error: NotSupportedException: secondary cleanup error", stepCrashEx.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SequentialRunsOnSharedFixtureEnforceStrictStateIsolationAndRespectDefaultOptions()
    {
        var dirty = RunTestScene<DirtyStateScene>();
        Assert.True(dirty.Succeeded);

        var clean = RunTestScene<CleanStateAssertionScene>();
        Assert.True(clean.Succeeded);
        Assert.Equal(new Vector2(1024f, 600f), CleanStateAssertionScene.ObservedSize);
    }

    private static class TearDownFlag
    {
        public static bool Executed { get; set; }

        public static void Reset() => Executed = false;
    }

    private sealed partial class RunnerAgnosticCounterScene : TestScene
    {
        private int count;

        public RunnerAgnosticCounterScene()
        {
            AddStep("increment", () => count++);
            AddWaitStep("wait 1 frame", 1);
            AddAssert("count is 1", () => TestAssert.Equal(1, count));
        }
    }

    private sealed partial class RunnerAgnosticManualClickScene : ManualInputTestScene
    {
        private readonly ClickProbeBox box = new()
        {
            Position = new Vector2(40f, 40f),
            Size = new Vector2(120f, 60f),
        };

        public RunnerAgnosticManualClickScene()
        {
            AddStep("add box", () => Add(box));
            AddStep("click box", () => Click(box));
            AddAssert("click registered", () => TestAssert.Equal(1, box.Clicks));
        }

        private sealed class ClickProbeBox : Box
        {
            public int Clicks { get; private set; }

            public override bool HandlePositionalInput => true;

            protected override bool OnClick(ClickEvent e)
            {
                Clicks++;
                return true;
            }
        }
    }

    private sealed partial class FailingAssertTestScene : TestScene
    {
        public FailingAssertTestScene()
        {
            AddStep("setup", static () => { });
            AddAssert("check value", static () => false, "value mismatch");
            AddTearDownStep("teardown", static () => TearDownFlag.Executed = true);
        }
    }

    private sealed partial class TimingOutUntilTestScene : TestScene
    {
        public TimingOutUntilTestScene()
        {
            AddUntilStep("never completes", static () => false, maxFrames: 3);
        }
    }

    private sealed partial class LoadExceptionTestScene : TestScene
    {
        protected override void Load()
        {
            throw new InvalidOperationException("load failure");
        }
    }

    private sealed partial class StepExceptionWithTearDownErrorScene : TestScene
    {
        public StepExceptionWithTearDownErrorScene()
        {
            AddStep("throw primary", static () => throw new InvalidOperationException("primary step error"));
            AddTearDownStep("throw secondary", static () => throw new NotSupportedException("secondary cleanup error"));
        }
    }

    private sealed partial class DirtyStateScene : TestScene
    {
        [Resolved]
        private IClipboard clipboard { get; set; } = null!;

        [Resolved]
        private InputManager inputManager { get; set; } = null!;

        public DirtyStateScene()
        {
            AddStep("mutate shared host state", () =>
            {
                clipboard.SetText("stale-clipboard-data");
                var target = new FocusStub();
                Add(target);
                inputManager.ChangeFocus(target);
                TestAssert.True(target.HasFocus);
            });
        }

        private sealed class FocusStub : Drawable
        {
            public override bool AcceptsFocus => true;
        }
    }

    private sealed partial class CleanStateAssertionScene : TestScene
    {
        public static Vector2 ObservedSize { get; private set; }

        [Resolved]
        private IClipboard clipboard { get; set; } = null!;

        [Resolved]
        private InputManager inputManager { get; set; } = null!;

        public CleanStateAssertionScene()
        {
            AddAssert("shared state is clean and viewport matches DefaultOptions", () =>
            {
                ObservedSize = DrawSize;
                TestAssert.Equal(string.Empty, clipboard.GetText());
                TestAssert.Null(inputManager.FocusedDrawable);
                TestAssert.Equal(InputState.EMPTY, inputManager.CurrentState);
            });
        }
    }
}
