using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Testing.Browser;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class TestingFrameworkChecks
{
    public static void Run()
    {
        var phase10Registry = Phase10AotRegistry.CreateRegistry();
        var filtered = new List<TestSceneDescriptor>();
        phase10Registry.Filter("Manual", filtered);

        if (phase10Registry.Scenes.Count < 2 || filtered.Count != 1)
            throw new InvalidOperationException("Phase 10 TestSceneRegistry compile-time discovery or filtering failed under NativeAOT.");

        var stepResult = HeadlessTestSceneRunner.Run<Phase10AotStepShowcaseScene>();

        if (!stepResult.Succeeded || stepResult.PassedSteps < 7 || stepResult.TearDownStepsPassed != 1)
            throw new InvalidOperationException("Phase 10 HeadlessTestSceneRunner<TestScene> failed under NativeAOT.");

        var manualDescriptor = filtered[0];
        var manualResult = HeadlessTestSceneRunner.Run(manualDescriptor);

        if (!manualResult.Succeeded)
            throw new InvalidOperationException("Phase 10 HeadlessTestSceneRunner(TestSceneDescriptor) failed for ManualInputTestScene under NativeAOT.");

        var scenarioFiltered = new List<TestSceneDescriptor>();
        phase10Registry.Filter("Second Scenario", scenarioFiltered);

        if (scenarioFiltered.Count != 1 || scenarioFiltered[0].Scenarios.Count != 2)
            throw new InvalidOperationException("Phase 10 [TestScenario] compile-time discovery or filtering failed under NativeAOT.");

        var multiScenarioDescriptor = scenarioFiltered[0];

        if (multiScenarioDescriptor.Scenarios[0].Name != "First Scenario"
            || multiScenarioDescriptor.Scenarios[1].Name != "Second Scenario")
        {
            throw new InvalidOperationException("Phase 10 [TestScenario] ordering failed under NativeAOT.");
        }

        for (var i = 0; i < multiScenarioDescriptor.Scenarios.Count; i++)
        {
            var scenarioResult = HeadlessTestSceneRunner.Run(multiScenarioDescriptor, multiScenarioDescriptor.Scenarios[i]);

            if (!scenarioResult.Succeeded)
                throw new InvalidOperationException($"Phase 10 [TestScenario] '{multiScenarioDescriptor.Scenarios[i].Name}' failed under NativeAOT.");
        }

        // Exercise interactive ToggleTestStep / SliderTestStep value propagation via TestScene registration.
        using var controlScene = new Phase10AotStepShowcaseScene();
        ToggleTestStep? toggleStep = null;
        SliderTestStep? sliderStep = null;

        for (var i = 0; i < controlScene.Steps.Steps.Count; i++)
        {
            if (controlScene.Steps.Steps[i] is ToggleTestStep toggle)
                toggleStep = toggle;
            else if (controlScene.Steps.Steps[i] is SliderTestStep slider)
                sliderStep = slider;
        }

        if (toggleStep is null || sliderStep is null)
            throw new InvalidOperationException("Phase 10 interactive ToggleTestStep / SliderTestStep discovery failed under NativeAOT.");

        toggleStep.SetValue(true);
        sliderStep.SetNormalizedValue(0.75);

        if (!controlScene.ToggleValue || controlScene.SliderValue != 75)
            throw new InvalidOperationException("Phase 10 ToggleTestStep / SliderTestStep invocation failed under NativeAOT.");

        using var browserHost = new Phase10BrowserSmokeHost();
        using var browserGame = new TestBrowserGame(
            phase10Registry,
            new TestBrowserOptions
            {
                AutoRunOnSelect = false,
                InitialSceneName = "AOT Step Showcase",
                UseContrastBackdrop = false,
            });

        browserHost.AttachGame(browserGame);
        browserHost.RunFrames(browserGame, 200);

        if (!browserHost.Verified || browserHost.Renderer.LastFrameQuadCount < 1)
            throw new InvalidOperationException("Phase 10 TestBrowserGame verification failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 10 testing (TestScene, ManualInputTestScene, TestSceneClock, TestSceneRegistry, HeadlessTestSceneRunner, TestBrowserGame) verified under NativeAOT.");
    }
}

[TestSceneRegistry]
internal static partial class Phase10AotRegistry
{
}

[TestScene(Name = "AOT Step Showcase", Group = "Phase10")]
internal sealed partial class Phase10AotStepShowcaseScene : TestScene
{
    private Box? targetBox;
    private int repeatCounter;
    private bool tearDownRan;

    public bool ToggleValue { get; private set; }

    public int SliderValue { get; private set; } = 50;

    public Phase10AotStepShowcaseScene()
    {
        AddStep("setup scene box", () =>
        {
            Clear();
            repeatCounter = 0;
            tearDownRan = false;

            targetBox = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(64f, 64f),
                Color = Color4.WHITE,
            };

            Add(targetBox);
        });

        AddWaitStep("wait 1 frame", 1);

        AddStep("verify manual TestSceneClock controls", () =>
        {
            SceneClock.Stop();
            var before = SceneClock.CurrentTime;
            SceneClock.Rate = 2.0;
            SceneClock.QueueStep(16.0);
            SceneClock.Start();
            if (before < 0.0)
                throw new InvalidOperationException("Unexpected negative TestSceneClock time.");
        });

        AddWaitTimeStep("advance scene clock", 30.0);

        AddRepeatStep("increment repeat counter", () => repeatCounter++, count: 3);

        AddUntilStep("until repeat counter reaches 3", () => repeatCounter == 3, maxFrames: 10);

        AddToggleStep("aot toggle step", v => ToggleValue = v);
        AddSliderStep("aot slider step", 0, 100, 50, v => SliderValue = v);

        AddAssert("assert target box and repeat count", () =>
        {
            TestAssert.NotNull(targetBox);
            TestAssert.Equal(3, repeatCounter);
            TestAssert.False(tearDownRan);
        });

        AddTearDownStep("aot teardown step", () => tearDownRan = true);
    }
}

[TestScene(Name = "AOT Manual Input", Group = "Input")]
internal sealed partial class Phase10AotManualInputScene : ManualInputTestScene
{
    private ClickTarget? box;

    public Phase10AotManualInputScene()
    {
        AddStep("mount target", () =>
        {
            Clear();
            box = new ClickTarget
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(80f, 40f),
                Color = Color4.FromRgba(0x1F6FEBFF),
            };
            Add(box);
        });

        AddStep("synthetic click and text", () =>
        {
            TestAssert.NotNull(box);
            MoveMouseTo(box);
            Click(box);
            TapKey(Key.A);
            TypeText("aot");
            EditText("im", 0, 2);
            EditText(string.Empty);
        });

        AddAssert("verify click recorded", () =>
        {
            TestAssert.NotNull(box);
            TestAssert.Equal(1, box.Clicks);
        });
    }

    private sealed class ClickTarget : Box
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

[TestScene(Name = "AOT Multi Scenario", Group = "Phase10")]
internal sealed partial class Phase10AotMultiScenarioScene : TestScene
{
    private int counter;

    protected override void SetUpSteps()
    {
        AddStep("initialize counter", () => counter = 10);
    }

    [TestScenario("Second Scenario", Order = 2)]
    public void SecondScenario()
    {
        AddStep("multiply counter", () => counter *= 2);
        AddAssert("counter is 20", () => TestAssert.Equal(20, counter));
    }

    [TestScenario("First Scenario", Order = 1)]
    public void FirstScenario()
    {
        AddStep("increment counter", () => counter += 5);
        AddAssert("counter is 15", () => TestAssert.Equal(15, counter));
    }
}

internal sealed class Phase10BrowserSmokeHost : HeadlessGameHost
{
    private TestBrowserGame? game;
    private int frame;
    private int phase;

    public bool Verified { get; private set; }

    public void AttachGame(TestBrowserGame browserGame) => game = browserGame;

    protected override void OnUpdateFrame()
    {
        frame++;

        if (game is not null)
        {
            switch (phase)
            {
                case 0 when frame >= 2:
                    if (game.ActiveDescriptor?.Name != "AOT Step Showcase" || game.ActiveScene is null)
                        throw new InvalidOperationException("TestBrowserGame failed to mount initial scene under NativeAOT.");

                    game.ToggleBackdrop();
                    game.ToggleAutoRun();
                    game.ToggleAutoRun();
                    game.ToggleClockPaused();
                    game.StepClockOnce(16.0);
                    game.CycleClockRate();
                    game.ToggleClockPaused();
                    game.RunAllSteps();
                    phase = 1;
                    break;

                case 1:
                    if (game.ActiveScene?.Steps.State == StepRunnerState.Completed)
                    {
                        game.ResetActiveScene();
                        game.StepNext();
                        game.RunToStep(1);

                        // Touch TestBrowserAction enum values under NativeAOT.
                        if (!Enum.IsDefined(TestBrowserAction.FocusSearch)
                            || !Enum.IsDefined(TestBrowserAction.RunAll)
                            || !Enum.IsDefined(TestBrowserAction.StepNext)
                            || !Enum.IsDefined(TestBrowserAction.ResetScene)
                            || !Enum.IsDefined(TestBrowserAction.ToggleClockPlayPause))
                        {
                            throw new InvalidOperationException("TestBrowserAction check failed under NativeAOT.");
                        }

                        game.SetSearchFilter("Manual");
                        if (game.FilteredScenes.Count != 1)
                            throw new InvalidOperationException("TestBrowserGame.SetSearchFilter failed under NativeAOT.");

                        game.SelectScene(game.FilteredScenes[0]);
                        game.ToggleLiveInput();
                        game.RunAllSteps();
                        phase = 2;
                    }
                    else if (frame >= 150)
                    {
                        throw new InvalidOperationException("TestBrowserGame failed to run showcase steps under NativeAOT.");
                    }
                    else
                    {
                        Thread.Sleep(1);
                    }

                    break;

                case 2:
                    if (game.ActiveScene is Phase10AotManualInputScene manualScene
                        && manualScene.Steps.State == StepRunnerState.Completed)
                    {
                        if (!manualScene.UseParentInput)
                            throw new InvalidOperationException("TestBrowserGame failed to enable UseParentInput under NativeAOT.");

                        if (!SpinWait.SpinUntil(() => Renderer.LastFrameQuadCount >= 1, TimeSpan.FromSeconds(5)))
                            throw new InvalidOperationException("TestBrowserGame DrawThread failed to render quads under NativeAOT.");

                        Verified = true;
                        Threads.Update.RequestStop();
                        Exit();
                    }
                    else if (frame >= 190)
                    {
                        throw new InvalidOperationException("TestBrowserGame failed ManualInputTestScene execution under NativeAOT.");
                    }
                    else
                    {
                        Thread.Sleep(1);
                    }

                    break;
            }
        }

        base.OnUpdateFrame();
    }
}
