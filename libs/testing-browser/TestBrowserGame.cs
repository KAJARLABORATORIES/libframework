using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing.Browser.Controls;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser;

/// <summary>
/// Interactive visual test browser built on <see cref="UI"/> controls for searching, running,
/// stepping through, and inspecting any runner-agnostic <see cref="TestScene"/> registered in a <see cref="TestSceneRegistry"/>.
/// </summary>
public sealed partial class TestBrowserGame : Game
{
    private const float toolbar_height = 48f;
    private const float sidebar_width = 260f;
    private const float step_panel_width = 320f;

    private static readonly double[] clock_rates = [0.1, 0.25, 0.5, 1.0, 2.0, 5.0];
    private static readonly string[] clock_rate_labels = ["0.1x", "0.25x", "0.5x", "1x", "2x", "5x"];

    private static readonly Color4 shell_bg = Color4.FromRgba(0x0D1117FF);
    private static readonly Color4 panel_bg = Color4.FromRgba(0x161B22FF);
    private static readonly Color4 border_color = Color4.FromRgba(0x30363DFF);
    private static readonly Color4 viewport_dark_bg = Color4.FromRgba(0x0B0E14FF);
    private static readonly Color4 viewport_contrast_bg = Color4.FromRgba(0x28303DFF);

    private readonly TestBrowserOptions options;
    private readonly List<TestSceneDescriptor> filteredDescriptors = [];
    private readonly List<(TestSceneDescriptor Descriptor, Button Button)> sceneButtons = [];
    private readonly List<StepRowControl> mainStepRows = [];
    private readonly List<StepRowControl> tearDownStepRows = [];

    private readonly Action<StepStateChangedEvent> onStepStateChangedAction;
    private readonly Action<StepRunnerState> onRunnerStateChangedAction;

    private TextBox searchBox = null!;
    private FillFlowContainer sceneListFlow = null!;
    private Container sceneHost = null!;
    private Box viewportBackdrop = null!;
    private Container stepScrollHost = null!;
    private FillFlowContainer stepListFlow = null!;
    private Container errorBanner = null!;
    private SpriteText errorText = null!;

    private SpriteText activeSceneTitle = null!;
    private SpriteText activeStatusLabel = null!;
    private SpriteText clockTimeLabel = null!;
    private Button playPauseButton = null!;
    private Button rateButton = null!;
    private Button autoRunButton = null!;
    private Button liveInputButton = null!;
    private Button backdropButton = null!;

    private int clockRateIndex = 3; // 1x
    private int lastSyncedStepCount = -1;
    private long lastDisplayedDeciseconds = long.MinValue;
    private bool lastObservedClockRunning;
    private double elapsedBrowserSeconds;
    private bool isSyncingSearchBox;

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
    public IReadOnlyList<TestSceneDescriptor> FilteredScenes => filteredDescriptors;

    internal IReadOnlyList<StepRowControl> MainStepRows => mainStepRows;

    internal bool IsErrorBannerShown => errorBanner.Alpha > 0f;

    internal string ErrorBannerMessage => errorText.Text;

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
        refreshRunnerHeader();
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
            refreshRunnerHeader();
            return;
        }

        scene.Steps.RunNextStep();
        refreshRunnerHeader();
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

        refreshRunnerHeader();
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

        refreshClockControls();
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

        rateButton.Text = clock_rate_labels[clockRateIndex];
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
        viewportBackdrop.Color = UseContrastBackdrop ? viewport_contrast_bg : viewport_dark_bg;
        refreshToolbarToggles();
    }

    /// <summary>
    /// Updates the sidebar scene search filter and refreshes visible scene buttons.
    /// </summary>
    public void SetSearchFilter(string? query)
    {
        var normalized = query ?? string.Empty;
        isSyncingSearchBox = true;

        try
        {
            searchBox.Text = normalized;
        }
        finally
        {
            isSyncingSearchBox = false;
        }

        rebuildSidebarList(normalized);
    }

    /// <summary>
    /// Transfers keyboard focus to the sidebar search <see cref="TextBox"/>.
    /// </summary>
    public void FocusSearchBox()
    {
        if (IsAttached)
            InputManager.ChangeFocus(searchBox);
    }

    /// <inheritdoc />
    protected override void Load()
    {
        var shell = new BrowserKeyBindingContainer(this)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var rootBackground = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = shell_bg,
            Depth = 10f,
        };

        var topToolbar = createToolbar();
        var leftSidebar = createSidebar();
        var rightPanel = createStepPanel();
        var centerViewport = createViewport();

        shell.AddRange([rootBackground, centerViewport, leftSidebar, rightPanel, topToolbar]);
        Root.Add(shell);

        rebuildSidebarList(string.Empty);
        refreshToolbarToggles();
        refreshClockControls();
        refreshRunnerHeader();

        var initialDescriptor = findInitialDescriptor();

        if (initialDescriptor is not null)
            loadScene(initialDescriptor, AutoRunOnSelect);
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        if (ActiveScene is { } scene)
        {
            if (scene.LoadState == LoadState.Loaded)
            {
                var currentStepCount = scene.Steps.Steps.Count + scene.Steps.TearDownSteps.Count;

                if (currentStepCount != lastSyncedStepCount)
                {
                    lastSyncedStepCount = currentStepCount;
                    rebuildStepRows(scene);
                }
            }

            var clock = scene.SceneClock;

            if (clock.IsRunning != lastObservedClockRunning)
                refreshClockControls();

            var deciseconds = (long)Math.Round(clock.CurrentTime / 100.0);

            if (deciseconds != lastDisplayedDeciseconds)
            {
                lastDisplayedDeciseconds = deciseconds;
                clockTimeLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{clock.CurrentTime:F0} ms");
            }
        }

        if (options.AutoExitAfter is { } limit)
        {
            elapsedBrowserSeconds += Root.ElapsedFrameTime / 1000.0;

            if (elapsedBrowserSeconds >= limit.TotalSeconds)
                Exit();
        }

        AfterUpdateHook?.Invoke();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            detachActiveSceneHandlers();

        base.Dispose(disposing);
    }

    private Container createToolbar()
    {
        var toolbar = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, toolbar_height),
            Depth = 0f,
        };

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = panel_bg,
            Depth = 2f,
        };

        var bottomBorder = new Box
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 1f),
            Color = border_color,
            Depth = 1f,
        };

        var leftInfo = new FillFlowContainer
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.X,
            Height = 30f,
            X = 14f,
            Spacing = new Vector2(12f, 0f),
        };

        var brandLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 16f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x58A6FFFF),
            Text = "TestBrowser",
        };

        activeSceneTitle = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 15f),
            Color = Color4.FromRgba(0xE6EDF3FF),
            Text = "No scene selected",
        };

        activeStatusLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x8B949EFF),
            Text = "IDLE",
        };

        leftInfo.AddRange([brandLabel, activeSceneTitle, activeStatusLabel]);

        var rightControls = new FillFlowContainer
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.X,
            Height = 30f,
            X = -12f,
            Spacing = new Vector2(6f, 0f),
        };

        clockTimeLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 13f),
            Color = Color4.FromRgba(0x8B949EFF),
            Text = "0 ms",
        };

        playPauseButton = createToolbarButton("Pause", 64f, ToggleClockPaused);
        var stepClockButton = createToolbarButton("+16ms", 64f, () => StepClockOnce(16.0));
        rateButton = createToolbarButton(clock_rate_labels[clockRateIndex], 54f, CycleClockRate);
        autoRunButton = createToolbarButton("Auto: ON", 84f, ToggleAutoRun);
        liveInputButton = createToolbarButton("Live: OFF", 84f, ToggleLiveInput);
        backdropButton = createToolbarButton("Bg: Dark", 76f, ToggleBackdrop);

        rightControls.AddRange([
            clockTimeLabel,
            playPauseButton,
            stepClockButton,
            rateButton,
            autoRunButton,
            liveInputButton,
            backdropButton,
        ]);

        toolbar.AddRange([bg, bottomBorder, leftInfo, rightControls]);
        return toolbar;
    }

    private Container createSidebar()
    {
        var sidebar = new Container
        {
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(sidebar_width, 1f),
            Padding = new MarginPadding(0f, toolbar_height, 0f, 0f),
            Depth = 1f,
        };

        var inner = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = panel_bg,
            Depth = 2f,
        };

        var rightBorder = new Box
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(1f, 1f),
            Color = border_color,
            Depth = 1f,
        };

        var searchContainer = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 48f),
            Padding = MarginPadding.FromHorizontalVertical(8f, 8f),
            Depth = 0f,
        };

        searchBox = new TextBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            PlaceholderText = "Search scenes (Ctrl+F)...",
            Font = new FontUsage(size: 13f),
        };
        searchBox.Current.BindValueChanged(e =>
        {
            if (!isSyncingSearchBox)
                rebuildSidebarList(e.NewValue);
        });
        searchContainer.Add(searchBox);

        var scrollHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(6f, 48f, 6f, 8f),
            Depth = 0f,
        };

        var sceneScroll = new ScrollContainer(Direction.Vertical)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        sceneListFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 4f),
        };

        sceneScroll.Add(sceneListFlow);
        scrollHost.Add(sceneScroll);
        inner.AddRange([bg, rightBorder, scrollHost, searchContainer]);
        sidebar.Add(inner);
        return sidebar;
    }

    private Container createStepPanel()
    {
        var panel = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(step_panel_width, 1f),
            Padding = new MarginPadding(0f, toolbar_height, 0f, 0f),
            Depth = 1f,
        };

        var inner = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = panel_bg,
            Depth = 2f,
        };

        var leftBorder = new Box
        {
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(1f, 1f),
            Color = border_color,
            Depth = 1f,
        };

        var actionsBar = new FillFlowContainer
        {
            Direction = FillDirection.Horizontal,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 44f),
            Padding = MarginPadding.FromHorizontalVertical(8f, 7f),
            Spacing = new Vector2(6f, 0f),
            Depth = 0f,
        };

        var runAllButton = createToolbarButton("Run All", 96f, RunAllSteps);
        runAllButton.BackgroundColor = Color4.FromRgba(0x238636FF);
        runAllButton.HoverColor = Color4.FromRgba(0x2EA043FF);
        runAllButton.PressedColor = Color4.FromRgba(0x196C2EFF);

        var stepNextButton = createToolbarButton("Step Next", 98f, StepNext);
        var resetButton = createToolbarButton("Reset", 94f, ResetActiveScene);
        actionsBar.AddRange([runAllButton, stepNextButton, resetButton]);

        stepScrollHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(8f, 46f, 8f, 8f),
            Depth = 0f,
        };

        var stepScroll = new ScrollContainer(Direction.Vertical)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        stepListFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 6f),
        };

        stepScroll.Add(stepListFlow);
        stepScrollHost.Add(stepScroll);

        errorBanner = new Container
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 92f),
            Alpha = 0f,
            Depth = 0f,
        };

        var errorBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x3D181CFF),
            Depth = 1f,
        };

        var errorBorder = new Box
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 2f),
            Color = Color4.FromRgba(0xF85149FF),
            Depth = 0f,
        };

        var errorScroll = new ScrollContainer(Direction.Vertical)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(8f),
            Depth = 0f,
        };

        errorText = new SpriteText
        {
            AllowMultiline = true,
            MaxWidth = step_panel_width - 28f,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0xFFA198FF),
        };

        errorScroll.Add(errorText);
        errorBanner.AddRange([errorBg, errorBorder, errorScroll]);

        inner.AddRange([bg, leftBorder, stepScrollHost, actionsBar, errorBanner]);
        panel.Add(inner);
        return panel;
    }

    private Container createViewport()
    {
        var container = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = new MarginPadding(sidebar_width, toolbar_height, step_panel_width, 0f),
            Depth = 2f,
        };

        var maskContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Masking = true,
        };

        viewportBackdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = UseContrastBackdrop ? viewport_contrast_bg : viewport_dark_bg,
            Depth = 1f,
        };

        sceneHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Depth = 0f,
        };

        maskContainer.AddRange([viewportBackdrop, sceneHost]);
        container.Add(maskContainer);
        return container;
    }

    private static Button createToolbarButton(string text, float width, Action onClick)
        => new()
        {
            Size = new Vector2(width, 30f),
            Text = text,
            Font = new FontUsage(size: 12f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x21262DFF),
            HoverColor = Color4.FromRgba(0x30363DFF),
            PressedColor = Color4.FromRgba(0x161B22FF),
            Action = onClick,
        };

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

    private void rebuildSidebarList(string query)
    {
        Registry.Filter(query, filteredDescriptors);
        sceneButtons.Clear();
        sceneListFlow.Clear(disposeImmediately: true);

        string? lastGroup = null;

        for (var i = 0; i < filteredDescriptors.Count; i++)
        {
            var descriptor = filteredDescriptors[i];

            if (!string.Equals(lastGroup, descriptor.Group, StringComparison.Ordinal))
            {
                lastGroup = descriptor.Group;
                sceneListFlow.Add(new SpriteText
                {
                    Font = new FontUsage(size: 12f, weight: "SemiBold"),
                    Color = Color4.FromRgba(0x8B949EFF),
                    Text = string.IsNullOrWhiteSpace(lastGroup) ? "General" : lastGroup,
                });
            }

            var capturedDescriptor = descriptor;
            var button = new Button
            {
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(1f, 32f),
                Text = descriptor.Name,
                Font = new FontUsage(size: 13f),
                Action = () => SelectScene(capturedDescriptor),
            };

            sceneButtons.Add((descriptor, button));
            sceneListFlow.Add(button);
        }

        refreshSidebarSelection();
    }

    private void loadScene(TestSceneDescriptor descriptor, bool autoRun)
    {
        detachActiveSceneHandlers();
        sceneHost.Clear(disposeImmediately: true);

        ActiveDescriptor = descriptor;
        ActiveScene = null;
        lastSyncedStepCount = -1;
        lastDisplayedDeciseconds = long.MinValue;
        clearErrorBanner();

        var scene = descriptor.Factory();
        scene.SceneClock.Rate = clock_rates[clockRateIndex];

        if (scene is ManualInputTestScene manualScene)
            manualScene.UseParentInput = LiveInputEnabled;

        scene.Steps.StepStateChanged += onStepStateChangedAction;
        scene.Steps.StateChanged += onRunnerStateChangedAction;

        ActiveScene = scene;
        sceneHost.Add(scene);
        rebuildStepRows(scene);

        if (autoRun)
            scene.Steps.RunAll();

        activeSceneTitle.Text = descriptor.FullName;
        refreshSidebarSelection();
        refreshClockControls();
        refreshToolbarToggles();
        refreshRunnerHeader();
    }

    private void detachActiveSceneHandlers()
    {
        if (ActiveScene is not { } scene)
            return;

        scene.Steps.StepStateChanged -= onStepStateChangedAction;
        scene.Steps.StateChanged -= onRunnerStateChangedAction;
    }

    private void rebuildStepRows(TestScene scene)
    {
        mainStepRows.Clear();
        tearDownStepRows.Clear();
        stepListFlow.Clear(disposeImmediately: true);

        var mainSteps = scene.Steps.Steps;

        for (var i = 0; i < mainSteps.Count; i++)
        {
            var row = new StepRowControl(mainSteps[i], i, isTearDown: false, RunToStep);
            mainStepRows.Add(row);
            stepListFlow.Add(row);
        }

        var tearDownSteps = scene.Steps.TearDownSteps;

        for (var i = 0; i < tearDownSteps.Count; i++)
        {
            var row = new StepRowControl(tearDownSteps[i], i, isTearDown: true, onStepActivated: null);
            tearDownStepRows.Add(row);
            stepListFlow.Add(row);
        }

        lastSyncedStepCount = mainSteps.Count + tearDownSteps.Count;
    }

    private void onStepStateChanged(StepStateChangedEvent e)
    {
        if (e.Step.Kind == TestStepKind.TearDown)
        {
            if (e.Index >= 0 && e.Index < tearDownStepRows.Count)
                tearDownStepRows[e.Index].RefreshStatus();
        }
        else if (e.Index >= 0 && e.Index < mainStepRows.Count)
        {
            mainStepRows[e.Index].RefreshStatus();
        }
    }

    private void onRunnerStateChanged(StepRunnerState state)
    {
        refreshRunnerHeader();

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
                showErrorBanner(msg);
            }
        }
        else if (state != StepRunnerState.Failed)
        {
            clearErrorBanner();
        }
    }

    private void refreshSidebarSelection()
    {
        for (var i = 0; i < sceneButtons.Count; i++)
        {
            var (descriptor, button) = sceneButtons[i];
            var selected = ReferenceEquals(descriptor, ActiveDescriptor);

            button.BackgroundColor = selected
                ? Color4.FromRgba(0x1F6FEBFF)
                : Color4.FromRgba(0x21262DFF);
            button.HoverColor = selected
                ? Color4.FromRgba(0x388BFDFF)
                : Color4.FromRgba(0x30363DFF);
            button.PressedColor = selected
                ? Color4.FromRgba(0x1158C7FF)
                : Color4.FromRgba(0x161B22FF);
        }
    }

    private void refreshClockControls()
    {
        var isRunning = ActiveScene?.SceneClock.IsRunning ?? false;
        lastObservedClockRunning = isRunning;
        playPauseButton.Text = isRunning ? "Pause" : "Play";
    }

    private void refreshToolbarToggles()
    {
        autoRunButton.Text = AutoRunOnSelect ? "Auto: ON" : "Auto: OFF";
        autoRunButton.BackgroundColor = AutoRunOnSelect
            ? Color4.FromRgba(0x1F6FEBFF)
            : Color4.FromRgba(0x21262DFF);

        var supportsManualInput = ActiveScene is ManualInputTestScene;
        liveInputButton.Enabled.Value = supportsManualInput;
        liveInputButton.Text = LiveInputEnabled ? "Live: ON" : "Live: OFF";
        liveInputButton.BackgroundColor = supportsManualInput && LiveInputEnabled
            ? Color4.FromRgba(0x238636FF)
            : Color4.FromRgba(0x21262DFF);

        backdropButton.Text = UseContrastBackdrop ? "Bg: Light" : "Bg: Dark";
    }

    private void refreshRunnerHeader()
    {
        if (ActiveScene is not { } scene)
        {
            activeStatusLabel.Text = "IDLE";
            activeStatusLabel.Color = Color4.FromRgba(0x8B949EFF);
            return;
        }

        switch (scene.Steps.State)
        {
            case StepRunnerState.Running:
                activeStatusLabel.Text = "RUNNING";
                activeStatusLabel.Color = Color4.FromRgba(0xD29922FF);
                break;

            case StepRunnerState.Paused:
                activeStatusLabel.Text = "PAUSED";
                activeStatusLabel.Color = Color4.FromRgba(0x79C0FFFF);
                break;

            case StepRunnerState.Completed:
                activeStatusLabel.Text = "PASSED";
                activeStatusLabel.Color = Color4.FromRgba(0x3FB950FF);
                break;

            case StepRunnerState.Failed:
                activeStatusLabel.Text = "FAILED";
                activeStatusLabel.Color = Color4.FromRgba(0xF85149FF);
                break;

            default:
                activeStatusLabel.Text = "IDLE";
                activeStatusLabel.Color = Color4.FromRgba(0x8B949EFF);
                break;
        }
    }

    private void showErrorBanner(string message)
    {
        errorText.Text = message;
        errorBanner.Alpha = 1f;
        stepScrollHost.Padding = new MarginPadding(8f, 46f, 8f, 100f);
    }

    private void clearErrorBanner()
    {
        errorText.Text = string.Empty;
        errorBanner.Alpha = 0f;
        stepScrollHost.Padding = new MarginPadding(8f, 46f, 8f, 8f);
    }

    private sealed class BrowserKeyBindingContainer : KeyBindingContainer<TestBrowserAction>, IKeyBindingHandler<TestBrowserAction>
    {
        private static readonly InputKey primary_modifier = OperatingSystem.IsMacOS()
            ? InputKey.Super
            : InputKey.Control;

        private readonly TestBrowserGame browser;

        public BrowserKeyBindingContainer(TestBrowserGame browser)
        {
            this.browser = browser;
        }

        public override IEnumerable<KeyBinding<TestBrowserAction>> DefaultKeyBindings =>
        [
            new(new KeyCombination(primary_modifier, Key.F), TestBrowserAction.FocusSearch),
            new(new KeyCombination(primary_modifier, Key.Enter), TestBrowserAction.RunAll),
            new(new KeyCombination(Key.F10), TestBrowserAction.StepNext),
            new(new KeyCombination(Key.F5), TestBrowserAction.ResetScene),
            new(new KeyCombination(primary_modifier, Key.R), TestBrowserAction.ResetScene),
            new(new KeyCombination(primary_modifier, Key.Space), TestBrowserAction.ToggleClockPlayPause),
        ];

        public bool OnPressed(KeyBindingPressEvent<TestBrowserAction> e)
        {
            if (e.Repeat)
                return false;

            switch (e.Action)
            {
                case TestBrowserAction.FocusSearch:
                    browser.FocusSearchBox();
                    return true;

                case TestBrowserAction.RunAll:
                    browser.RunAllSteps();
                    return true;

                case TestBrowserAction.StepNext:
                    browser.StepNext();
                    return true;

                case TestBrowserAction.ResetScene:
                    browser.ResetActiveScene();
                    return true;

                case TestBrowserAction.ToggleClockPlayPause:
                    browser.ToggleClockPaused();
                    return true;

                default:
                    return false;
            }
        }
    }
}
