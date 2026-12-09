using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Tests;

[Collection("SDL")]
public sealed partial class TestSceneTests
{
    [Fact]
    public void TestSceneRedirectsContentIsolatesClockAndOrdersSetUpStepsBeforeConstructorSteps()
    {
        using var host = new HeadlessGameHost();
        using var scene = new SampleLifecycleTestScene();
        using var game = new SingleSceneTestGame(scene);

        host.RunFrames(game, 8);

        Assert.Equal(StepRunnerState.Completed, scene.Steps.State);
        Assert.Equal(
            ["setup-base", "setup-derived", "ctor-step-1", "ctor-assert-2", "teardown"],
            scene.ExecutionOrder);
        Assert.Same(scene.SharedService, scene.ResolvedInScene);
        Assert.NotNull(scene.AddedChild);
        Assert.Same(scene.SceneClock, scene.AddedChildClockBeforeClear);
        Assert.True(scene.AddedChild.IsDisposed);
        Assert.Equal(42, scene.ToggleValueCount);
        Assert.Equal(15, scene.SliderLatestValue);
        Assert.True(scene.ContentClearedWithoutRemovingSceneInfrastructure);
    }

    [Fact]
    public void TestSceneSupportsWaitTimeStepDrivenBySceneClock()
    {
        using var host = new HeadlessGameHost();
        using var scene = new TimedWaitTestScene();
        using var game = new SingleSceneTestGame(scene);

        host.RunFrames(game, 8);

        Assert.Equal(StepRunnerState.Completed, scene.Steps.State);
        Assert.True(scene.CompletedAtSceneTime >= 45.0);
    }

    private sealed partial class SingleSceneTestGame : Game
    {
        private readonly TestScene scene;

        public SingleSceneTestGame(TestScene scene)
        {
            this.scene = scene;
            scene.SceneClock.FixedFrameDeltaMs = 16.0;
        }

        protected override void Load()
        {
            Root.Add(scene);
            scene.Steps.RunAll();
        }
    }

    private sealed class DummyService
    {
        public string Tag { get; } = "injected-service";
    }

    private abstract partial class BaseLifecycleTestScene : TestScene
    {
        [Cached]
        public DummyService SharedService { get; } = new();

        public List<string> ExecutionOrder { get; } = [];

        protected override void SetUpSteps()
        {
            base.SetUpSteps();
            AddStep("base setup", () => ExecutionOrder.Add("setup-base"));
        }
    }

    private sealed partial class SampleLifecycleTestScene : BaseLifecycleTestScene
    {
        [Resolved]
        public DummyService ResolvedInScene { get; private set; } = null!;

        public Box? AddedChild { get; private set; }

        public Timing.IClock? AddedChildClockBeforeClear { get; private set; }

        public int ToggleValueCount { get; private set; }

        public int SliderLatestValue { get; private set; }

        public bool ContentClearedWithoutRemovingSceneInfrastructure { get; private set; }

        public SampleLifecycleTestScene()
        {
            AddStep("create child", () =>
            {
                ExecutionOrder.Add("ctor-step-1");
                AddedChild = new Box { Size = new Vector2(40f, 40f) };
                Add(AddedChild);
            });

            AddAssert("verify child loaded and cleared cleanly", () =>
            {
                ExecutionOrder.Add("ctor-assert-2");
                TestAssert.NotNull(AddedChild);
                AddedChildClockBeforeClear = AddedChild.Clock;
                TestAssert.Same(SceneClock, AddedChildClockBeforeClear);
                TestAssert.Equal("injected-service", ResolvedInScene.Tag);
                TestAssert.Equal(1, Children.Count);

                Clear();
                ContentClearedWithoutRemovingSceneInfrastructure = Children.Count == 0 && InternalChildren.Count == 1;
                TestAssert.True(ContentClearedWithoutRemovingSceneInfrastructure);
            });

            AddToggleStep("toggle", enabled =>
            {
                if (enabled)
                    ToggleValueCount = 42;
            }, initialValue: true);

            AddSliderStep("slider", 0, 20, 15, value => SliderLatestValue = value);

            AddTearDownStep("teardown", () => ExecutionOrder.Add("teardown"));
        }

        protected override void SetUpSteps()
        {
            base.SetUpSteps();
            AddStep("derived setup", () => ExecutionOrder.Add("setup-derived"));
        }
    }

    private sealed partial class TimedWaitTestScene : TestScene
    {
        public double CompletedAtSceneTime { get; private set; }

        public TimedWaitTestScene()
        {
            AddWaitStep("wait 1 frame", 1);
            AddWaitTimeStep("wait 30ms", 30.0);
            AddStep("capture time", () => CompletedAtSceneTime = SceneClock.CurrentTime);
        }
    }
}
