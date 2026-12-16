using System.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing.Browser.Controls;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser;

/// <summary>
/// Interactive visual test browser built on <see cref="UI"/> controls for searching, running,
/// stepping through, and inspecting any runner-agnostic <see cref="TestScene"/> registered in a <see cref="TestSceneRegistry"/>.
/// </summary>
public sealed partial class TestBrowserGame : Game
{
    private static readonly double[] clock_rates = [0.1, 0.25, 0.5, 1.0, 2.0, 5.0];
    private static readonly string[] clock_rate_labels = ["0.1x", "0.25x", "0.5x", "1x", "2x", "5x"];

    private readonly TestBrowserOptions options;
    private readonly Action<StepStateChangedEvent> onStepStateChangedAction;
    private readonly Action<StepRunnerState> onRunnerStateChangedAction;

    private BrowserToolbar toolbar = null!;
    private SceneSidebar sidebar = null!;
    private StepInspectorPanel stepPanel = null!;
    private SceneViewport viewport = null!;

    private int clockRateIndex = 3; // 1x
    private bool lastObservedClockRunning;
    private double elapsedBrowserSeconds;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestBrowserGame"/> class.
    /// </summary>
    /// <param name="registry">The scene registry browsed and executed by this browser.</param>
    /// <param name="options">Optional startup and layout configuration.</param>
    public TestBrowserGame(TestSceneRegistry registry, TestBrowserOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        Registry = registry;
        this.options = options ?? new TestBrowserOptions();

        AutoRunOnSelect = this.options.AutoRunOnSelect;
        UseContrastBackdrop = this.options.UseContrastBackdrop;

        onStepStateChangedAction = onStepStateChanged;
        onRunnerStateChangedAction = onRunnerStateChanged;
    }

    /// <summary>
    /// Gets the <see cref="TestSceneRegistry"/> exposed by this browser.
    /// </summary>
    public TestSceneRegistry Registry { get; }

    /// <summary>
    /// Gets the currently selected <see cref="TestSceneDescriptor"/>, if any.
    /// </summary>
    public TestSceneDescriptor? ActiveDescriptor { get; private set; }

    /// <summary>
    /// Gets the currently loaded <see cref="TestScene"/> instance, if any.
    /// </summary>
    public TestScene? ActiveScene { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether selecting a scene automatically executes all its steps.
    /// </summary>
    public bool AutoRunOnSelect { get; set; }

    /// <summary>
    /// Gets a value indicating whether live user input passthrough is currently active on a <see cref="ManualInputTestScene"/>.
    /// </summary>
    public bool LiveInputEnabled { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the higher-contrast viewport backdrop is active.
    /// </summary>
    public bool UseContrastBackdrop { get; private set; }

    /// <summary>
    /// Gets the current list of scenes matching the active sidebar search filter.
    /// </summary>
    public IReadOnlyList<TestSceneDescriptor> FilteredScenes => sidebar.FilteredScenes;

    internal IReadOnlyList<StepRowControl> MainStepRows => stepPanel.MainStepRows;

    internal bool IsErrorBannerShown => stepPanel.IsErrorBannerShown;

    internal string ErrorBannerMessage => stepPanel.ErrorBannerMessage;

    internal Action? AfterUpdateHook { get; set; }

    /// <summary>
    /// Selects <paramref name="descriptor"/>, disposes any previously active scene, and mounts a fresh instance.
    /// </summary>
    public void SelectScene(TestSceneDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        loadScene(descriptor, AutoRunOnSelect);
    }

    /// <summary>
    /// Starts or resumes executing all remaining steps in <see cref="ActiveScene"/>.
    /// </summary>
    public void RunAllSteps()
    {
        if (ActiveScene is not { } scene)
            return;

        if (scene.Steps.State is StepRunnerState.Completed or StepRunnerState.Failed && ActiveDescriptor is { } descriptor)
        {
            loadScene(descriptor, autoRun: true);
            return;
        }

        scene.Steps.RunAll();
        toolbar.SetRunnerState(scene.Steps.State);
    }

    /// <summary>
    /// Advances execution through the next pending step in <see cref="ActiveScene"/>.
    /// </summary>
    public void StepNext()
    {
        if (ActiveScene is not { } scene)
            return;

        if (scene.Steps.State is StepRunnerState.Completed or StepRunnerState.Failed && ActiveDescriptor is { } descriptor)
        {
            loadScene(descriptor, autoRun: false);
            ActiveScene?.Steps.RunNextStep();
            toolbar.SetRunnerState(ActiveScene?.Steps.State);
            return;
        }

        scene.Steps.RunNextStep();
        toolbar.SetRunnerState(scene.Steps.State);
    }

    /// <summary>
    /// Disposes and recreates <see cref="ActiveScene"/> from <see cref="ActiveDescriptor"/> without starting steps.
    /// </summary>
    public void ResetActiveScene()
    {
        if (ActiveDescriptor is not { } descriptor)
            return;

        loadScene(descriptor, autoRun: false);
    }

    /// <summary>
    /// Executes steps up to <paramref name="stepIndex"/>, recreating the scene cleanly if that step already ran.
    /// </summary>
    public void RunToStep(int stepIndex)
    {
        if (ActiveScene is not { } scene || ActiveDescriptor is not { } descriptor)
            return;

        var steps = scene.Steps;

        if (stepIndex < 0 || stepIndex >= steps.Steps.Count)
            return;

        var needsReset = steps.State is StepRunnerState.Completed or StepRunnerState.Failed
                         || steps.Steps[stepIndex].Status != StepStatus.Pending
                         || (steps.CurrentStepIndex >= 0 && stepIndex < steps.CurrentStepIndex);

        if (needsReset)
        {
            loadScene(descriptor, autoRun: false);
            scene = ActiveScene!;
            steps = scene.Steps;
        }

        if (stepIndex < steps.Steps.Count)
            steps.RunToStep(stepIndex);

        toolbar.SetRunnerState(scene.Steps.State);
    }

    /// <summary>
    /// Toggles pause/resume state on the active <see cref="TestScene.SceneClock"/>.
    /// </summary>
    public void ToggleClockPaused()
    {
        if (ActiveScene is not { } scene)
            return;

        if (scene.SceneClock.IsRunning)
            scene.SceneClock.Stop();
        else
            scene.SceneClock.Start();

        refreshClockState();
    }

    /// <summary>
    /// Queues a single deterministic step of <paramref name="deltaMs"/> milliseconds on <see cref="TestScene.SceneClock"/>.
    /// </summary>
    public void StepClockOnce(double deltaMs = 16.0)
    {
        if (ActiveScene is not { } scene)
            return;

        scene.SceneClock.QueueStep(deltaMs);
    }

    /// <summary>
    /// Cycles the <see cref="TestScene.SceneClock"/> playback rate through preset multipliers (<c>0.1x</c>–<c>5x</c>).
    /// </summary>
    public void CycleClockRate()
    {
        clockRateIndex = (clockRateIndex + 1) % clock_rates.Length;
        var rate = clock_rates[clockRateIndex];

        if (ActiveScene is { } scene)
            scene.SceneClock.Rate = rate;

        toolbar.SetRateLabel(clock_rate_labels[clockRateIndex]);
    }

    /// <summary>
    /// Sets the <see cref="TestScene.SceneClock"/> playback rate multiplier directly.
    /// </summary>
    /// <param name="rate">A positive finite rate multiplier (for example, <c>0.5</c>, <c>1.0</c>, <c>2.0</c>).</param>
    public void SetClockRate(double rate)
    {
        if (!double.IsFinite(rate) || rate <= 0)
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "Clock rate must be a positive finite number.");

        if (ActiveScene is { } scene)
            scene.SceneClock.Rate = rate;

        toolbar.SetRateLabel($"{rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x");
    }

    /// <summary>
    /// Explicitly pauses or resumes the active <see cref="TestScene.SceneClock"/>.
    /// </summary>
    public void SetClockPaused(bool paused)
    {
        if (ActiveScene is not { } scene)
            return;

        if (paused)
            scene.SceneClock.Stop();
        else
            scene.SceneClock.Start();

        refreshClockState();
    }

    /// <summary>
    /// Toggles <see cref="AutoRunOnSelect"/>.
    /// </summary>
    public void ToggleAutoRun()
    {
        AutoRunOnSelect = !AutoRunOnSelect;
        refreshToolbarToggles();
    }

    /// <summary>
    /// Toggles live parent input passthrough when <see cref="ActiveScene"/> is a <see cref="ManualInputTestScene"/>.
    /// </summary>
    public void ToggleLiveInput()
    {
        LiveInputEnabled = !LiveInputEnabled;

        if (ActiveScene is ManualInputTestScene manualScene)
            manualScene.UseParentInput = LiveInputEnabled;

        refreshToolbarToggles();
    }

    /// <summary>
    /// Toggles between the standard dark viewport backdrop and the higher-contrast backdrop.
    /// </summary>
    public void ToggleBackdrop()
    {
        UseContrastBackdrop = !UseContrastBackdrop;
        viewport.SetContrastBackdrop(UseContrastBackdrop);
        refreshToolbarToggles();
    }

    /// <summary>
    /// Updates the sidebar scene search filter and refreshes visible scene buttons.
    /// </summary>
    public void SetSearchFilter(string? query)
        => sidebar.SetSearchFilter(query, ActiveDescriptor);

    /// <summary>
    /// Transfers keyboard focus to the sidebar search <see cref="TextBox"/>.
    /// </summary>
    public void FocusSearchBox()
    {
        if (IsAttached)
            InputManager.ChangeFocus(sidebar.SearchBox);
    }

    /// <inheritdoc />
    protected override void Load()
    {
        var shell = new BrowserKeyBindingContainer(this);

        var rootBackground = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = BrowserTheme.SHELL_BG,
            Depth = 10f,
        };

        viewport = new SceneViewport(UseContrastBackdrop);
        sidebar = new SceneSidebar(Registry, SelectScene);
        stepPanel = new StepInspectorPanel(RunAllSteps, StepNext, ResetActiveScene, RunToStep);
        toolbar = new BrowserToolbar(
            clock_rate_labels[clockRateIndex],
            ToggleClockPaused,
            () => StepClockOnce(16.0),
            CycleClockRate,
            ToggleAutoRun,
            ToggleLiveInput,
            ToggleBackdrop);

        shell.AddRange([rootBackground, viewport, sidebar, stepPanel, toolbar]);
        Root.Add(shell);

        sidebar.RebuildList(string.Empty, ActiveDescriptor);
        refreshToolbarToggles();
        refreshClockState();
        toolbar.SetRunnerState(null);

        var initialDescriptor = findInitialDescriptor();

        if (initialDescriptor is not null)
            loadScene(initialDescriptor, AutoRunOnSelect);
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();
        UpdateBrowserState();
        AfterUpdateHook?.Invoke();
    }

    internal void UpdateBrowserState()
    {
        if (ActiveScene is { } scene)
        {
            stepPanel.SyncStepsIfNeeded(scene);

            var clock = scene.SceneClock;

            if (clock.IsRunning != lastObservedClockRunning)
                refreshClockState();

            toolbar.UpdateClockTime(clock.CurrentTime);
        }

        if (options.AutoExitAfter is { } limit)
        {
            elapsedBrowserSeconds += Root.ElapsedFrameTime / 1000.0;

            if (elapsedBrowserSeconds >= limit.TotalSeconds)
                Exit();
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            detachActiveSceneHandlers();

        base.Dispose(disposing);
    }

    private TestSceneDescriptor? findInitialDescriptor()
    {
        var scenes = Registry.Scenes;

        if (scenes.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(options.InitialSceneName))
        {
            for (var i = 0; i < scenes.Count; i++)
            {
                var candidate = scenes[i];

                if (string.Equals(candidate.FullName, options.InitialSceneName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(candidate.Name, options.InitialSceneName, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
        }

        return scenes[0];
    }

    private void loadScene(TestSceneDescriptor descriptor, bool autoRun)
    {
        detachActiveSceneHandlers();
        viewport.ClearScene();

        ActiveDescriptor = descriptor;
        ActiveScene = null;
        stepPanel.ResetStepTracking();
        toolbar.ResetClockDisplay();
        stepPanel.ClearError();

        var scene = descriptor.Factory();
        scene.SceneClock.Rate = clock_rates[clockRateIndex];

        if (scene is ManualInputTestScene manualScene)
            manualScene.UseParentInput = LiveInputEnabled;

        scene.Steps.StepStateChanged += onStepStateChangedAction;
        scene.Steps.StateChanged += onRunnerStateChangedAction;

        ActiveScene = scene;
        viewport.MountScene(scene);
        stepPanel.RebuildRows(scene);

        if (autoRun)
            scene.Steps.RunAll();

        toolbar.SetActiveSceneTitle(descriptor.FullName);
        sidebar.RefreshSelection(descriptor);
        refreshClockState();
        refreshToolbarToggles();
        toolbar.SetRunnerState(scene.Steps.State);
    }

    private void detachActiveSceneHandlers()
    {
        if (ActiveScene is not { } scene)
            return;

        scene.Steps.StepStateChanged -= onStepStateChangedAction;
        scene.Steps.StateChanged -= onRunnerStateChangedAction;
    }

    private void onStepStateChanged(StepStateChangedEvent e)
        => stepPanel.RefreshStep(e);

    private void onRunnerStateChanged(StepRunnerState state)
    {
        toolbar.SetRunnerState(state);

        if (state == StepRunnerState.Failed && ActiveScene is { } scene)
        {
            var failure = scene.Steps.FailureException;
            var tearDownEx = scene.Steps.TearDownException;

            if (failure is not null)
            {
                var stepTitle = scene.Steps.FailedStep?.Description ?? "Step";
                var msg = tearDownEx is not null && !ReferenceEquals(tearDownEx, failure)
                    ? $"{stepTitle}: {failure.Message}\nTeardown: {tearDownEx.Message}"
                    : $"{stepTitle}: {failure.Message}";
                stepPanel.ShowError(msg);
            }
        }
        else if (state != StepRunnerState.Failed)
        {
            stepPanel.ClearError();
        }
    }

    private void refreshClockState()
    {
        var isRunning = ActiveScene?.SceneClock.IsRunning ?? false;
        lastObservedClockRunning = isRunning;
        toolbar.SetClockRunning(isRunning);
    }

    private void refreshToolbarToggles()
        => toolbar.SetToggleStates(
            AutoRunOnSelect,
            ActiveScene is ManualInputTestScene,
            LiveInputEnabled,
            UseContrastBackdrop);
}
