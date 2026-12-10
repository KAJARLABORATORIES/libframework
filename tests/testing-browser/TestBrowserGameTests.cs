using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing.Browser.Controls;

namespace kajarlabs.Framework.Testing.Browser.Tests;

[Collection("SDL")]
public sealed class TestBrowserGameTests
{
    [Fact]
    public void BrowserLoadsRegistryFiltersBySearchTextBoxSwitchesAndDisposesScenes()
    {
        var registry = createSampleRegistry();
        using var host = new HeadlessGameHost();
        using var game = new TestBrowserGame(registry, new TestBrowserOptions { AutoRunOnSelect = true });

        TestScene? firstSceneInstance = null;
        var verified = false;
        var frame = 0;

        game.AfterUpdateHook = () =>
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.NotNull(game.ActiveDescriptor);
                    Assert.Equal("Alpha Scene", game.ActiveDescriptor.Name);
                    Assert.NotNull(game.ActiveScene);
                    firstSceneInstance = game.ActiveScene;
                    break;

                case 5:
                    Assert.Equal(StepRunnerState.Completed, game.ActiveScene!.Steps.State);

                    // Filter via TextBox text input.
                    game.FocusSearchBox();
                    host.InjectTextInput("Interactive");
                    break;

                case 7:
                    Assert.Single(game.FilteredScenes);
                    Assert.Equal("Interactive Scene", game.FilteredScenes[0].Name);

                    // Switch to the filtered ManualInputTestScene and verify previous scene is disposed.
                    game.SelectScene(game.FilteredScenes[0]);
                    Assert.True(firstSceneInstance!.IsDisposed);
                    Assert.IsType<SampleInteractiveScene>(game.ActiveScene);
                    break;

                case 12:
                    Assert.Equal(StepRunnerState.Completed, game.ActiveScene!.Steps.State);
                    verified = true;
                    host.Exit();
                    break;
            }
        };

        host.RunFrames(game, 30);
        Assert.True(verified);
    }

    [Fact]
    public void BrowserSupportsStepNextRunToStepResetToggleSliderControlsAndFailureBanner()
    {
        var registry = new TestSceneRegistry()
            .Register<SampleControlsScene>(name: "Controls", group: "UI")
            .Register<SampleFailingScene>(name: "Failing", group: "Errors");

        using var host = new HeadlessGameHost();
        using var game = new TestBrowserGame(
            registry,
            new TestBrowserOptions { AutoRunOnSelect = false, InitialSceneName = "UI/Controls" });

        var verified = false;
        var frame = 0;

        game.AfterUpdateHook = () =>
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.Equal(StepRunnerState.Idle, game.ActiveScene!.Steps.State);
                    game.StepNext();
                    break;

                case 4:
                    Assert.Equal(StepRunnerState.Paused, game.ActiveScene!.Steps.State);
                    Assert.Equal(StepStatus.Passed, game.ActiveScene.Steps.Steps[0].Status);
                    Assert.Equal(StepStatus.Pending, game.ActiveScene.Steps.Steps[1].Status);

                    // Run to step 2 (index 2).
                    game.RunToStep(2);
                    break;

                case 8:
                    Assert.Equal(StepStatus.Passed, game.ActiveScene!.Steps.Steps[2].Status);

                    // Drive ToggleTestStep and SliderTestStep directly through the step row controls.
                    var controlsScene = Assert.IsType<SampleControlsScene>(game.ActiveScene);
                    var toggleControl = game.MainStepRows[1].ToggleControl;
                    var sliderControl = game.MainStepRows[2].SliderControl;
                    Assert.NotNull(toggleControl);
                    Assert.NotNull(sliderControl);

                    toggleControl.TriggerClick();
                    Assert.True(controlsScene.ToggleFlag);

                    var sliderCenter = sliderControl.ScreenSpaceDrawQuad.Center;
                    host.InjectMouseMove(sliderCenter);
                    host.InjectMouseDown(MouseButton.Left, sliderCenter);
                    host.InjectMouseMove(sliderCenter + new Vector2(80f, 0f));
                    host.InjectMouseUp(MouseButton.Left, sliderCenter + new Vector2(80f, 0f));
                    break;

                case 11:
                    var sceneAfterDrag = Assert.IsType<SampleControlsScene>(game.ActiveScene);
                    Assert.True(sceneAfterDrag.SliderValue > 50);

                    // Clicking an earlier step (index 0) recreates the scene cleanly and runs up to index 0.
                    game.RunToStep(0);
                    break;

                case 13:
                    var recreatedScene = Assert.IsType<SampleControlsScene>(game.ActiveScene);
                    Assert.Equal(StepRunnerState.Paused, recreatedScene.Steps.State);
                    Assert.Equal(StepStatus.Passed, recreatedScene.Steps.Steps[0].Status);
                    Assert.Equal(StepStatus.Pending, recreatedScene.Steps.Steps[1].Status);

                    // Switch to failing scene: browser must surface failure cleanly without crashing.
                    game.AutoRunOnSelect = true;
                    game.SelectScene(registry.Scenes[0]); // Errors/Failing sorts before UI/Controls
                    break;

                case 17:
                    Assert.Equal(StepRunnerState.Failed, game.ActiveScene!.Steps.State);
                    Assert.True(game.IsErrorBannerShown);
                    Assert.Contains("boom browser assertion", game.ErrorBannerMessage, StringComparison.Ordinal);
                    verified = true;
                    host.Exit();
                    break;
            }
        };

        host.RunFrames(game, 35);
        Assert.True(verified);
    }

    [Fact]
    public void BrowserClockControlsLiveInputToggleBackdropAndKeyShortcutsWorkAndSteadyStateAllocatesZeroBytes()
    {
        var registry = new TestSceneRegistry()
            .Register<SampleInteractiveScene>(name: "Interactive", group: "Input");

        using var host = new HeadlessGameHost();
        using var game = new TestBrowserGame(registry, new TestBrowserOptions { AutoRunOnSelect = false });

        long steadyAllocBytes = -1;
        double pausedTimeBeforeStep = 0;
        var verified = false;
        var frame = 0;

        game.AfterUpdateHook = () =>
        {
            frame++;

            switch (frame)
            {
                case 2:
                    var manualScene = Assert.IsType<SampleInteractiveScene>(game.ActiveScene);
                    Assert.False(manualScene.UseParentInput);

                    game.ToggleLiveInput();
                    Assert.True(game.LiveInputEnabled);
                    Assert.True(manualScene.UseParentInput);

                    game.ToggleBackdrop();
                    Assert.True(game.UseContrastBackdrop);

                    // Pause clock and advance deterministically by 16ms.
                    game.ToggleClockPaused();
                    Assert.False(manualScene.SceneClock.IsRunning);
                    pausedTimeBeforeStep = manualScene.SceneClock.CurrentTime;
                    game.StepClockOnce(16.0);

                    // Test F10 shortcut -> StepNext.
                    host.InjectWindowFocus(true);
                    host.InjectKeyDown(Key.F10);
                    host.InjectKeyUp(Key.F10);
                    break;

                case 4:
                    var scene = game.ActiveScene!;
                    Assert.Equal(pausedTimeBeforeStep + 16.0, scene.SceneClock.CurrentTime, 4);
                    Assert.Equal(StepStatus.Passed, scene.Steps.Steps[0].Status);

                    game.CycleClockRate();
                    Assert.Equal(2.0, scene.SceneClock.Rate, 6);
                    break;

                case 15:
                    // Measure steady-state allocations across repeated browser state + UI subtree updates,
                    // isolated from parallel host/SDL OS window-event noise.
                    var steadyStartAlloc = GC.GetAllocatedBytesForCurrentThread();
                    for (var i = 0; i < 14; i++)
                    {
                        game.UpdateBrowserState();
                        game.InputManager.UpdateSubTree();
                    }

                    steadyAllocBytes = GC.GetAllocatedBytesForCurrentThread() - steadyStartAlloc;
                    verified = true;
                    host.Exit();
                    break;
            }
        };

        host.RunFrames(game, 30);
        Assert.True(verified);
        Assert.Equal(0L, steadyAllocBytes);
    }

    private static TestSceneRegistry createSampleRegistry()
        => new TestSceneRegistry()
            .Register<SampleAlphaScene>(name: "Alpha Scene", group: "Core")
            .Register<SampleInteractiveScene>(name: "Interactive Scene", group: "Input");

    private sealed partial class SampleAlphaScene : TestScene
    {
        public SampleAlphaScene()
        {
            AddStep("add box", () => Add(new Box { Size = new Vector2(80f, 80f), Color = Color4.WHITE }));
            AddAssert("has child", () => TestAssert.Equal(1, Children.Count));
        }
    }

    private sealed partial class SampleInteractiveScene : ManualInputTestScene
    {
        private readonly InteractiveBox box = new()
        {
            Position = new Vector2(50f, 50f),
            Size = new Vector2(100f, 50f),
        };

        public SampleInteractiveScene()
        {
            AddStep("add box", () => Add(box));
            AddStep("click box", () => Click(box));
            AddAssert("clicked once", () => TestAssert.Equal(1, box.Clicks));
        }

        private sealed class InteractiveBox : Box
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

    private sealed partial class SampleControlsScene : TestScene
    {
        public bool ToggleFlag { get; private set; }

        public int SliderValue { get; private set; }

        public SampleControlsScene()
        {
            AddStep("step 0", static () => { });
            AddToggleStep("toggle flag", v => ToggleFlag = v, initialValue: false);
            AddSliderStep("slider count", 0, 100, 25, v => SliderValue = v);
        }
    }

    private sealed partial class SampleFailingScene : TestScene
    {
        public SampleFailingScene()
        {
            AddAssert("always fails", static () => false, "boom browser assertion");
        }
    }
}
