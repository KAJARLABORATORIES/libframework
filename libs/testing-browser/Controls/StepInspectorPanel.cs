using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Right-side panel hosting step execution buttons, interactive <see cref="StepRowControl"/> entries,
/// and the failure banner.
/// </summary>
internal sealed class StepInspectorPanel : Container
{
    private readonly Action<int> onRunToStep;
    private readonly List<StepRowControl> mainStepRows = [];
    private readonly List<StepRowControl> tearDownStepRows = [];

    private readonly Container stepScrollHost;
    private readonly FillFlowContainer stepListFlow;
    private readonly Container errorBanner;
    private readonly SpriteText errorText;

    private int lastSyncedStepCount = -1;

    public StepInspectorPanel(
        Action onRunAll,
        Action onStepNext,
        Action onReset,
        Action<int> onRunToStep)
    {
        ArgumentNullException.ThrowIfNull(onRunAll);
        ArgumentNullException.ThrowIfNull(onStepNext);
        ArgumentNullException.ThrowIfNull(onReset);
        ArgumentNullException.ThrowIfNull(onRunToStep);

        this.onRunToStep = onRunToStep;

        Anchor = Anchor.TopRight;
        Origin = Anchor.TopRight;
        RelativeSizeAxes = Axes.Y;
        Size = new Vector2(BrowserTheme.STEP_PANEL_WIDTH, 1f);
        Padding = new MarginPadding(0f, BrowserTheme.TOOLBAR_HEIGHT, 0f, 0f);
        Depth = 1f;

        var inner = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = BrowserTheme.PANEL_BG,
            Depth = 2f,
        };

        var leftBorder = new Box
        {
            RelativeSizeAxes = Axes.Y,
            Size = new Vector2(1f, 1f),
            Color = BrowserTheme.BORDER_COLOR,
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

        var runAllButton = BrowserTheme.CreateToolbarButton("Run All", 96f, onRunAll);
        runAllButton.BackgroundColor = BrowserTheme.ACCENT_GREEN;
        runAllButton.HoverColor = BrowserTheme.ACCENT_GREEN_HOVER;
        runAllButton.PressedColor = BrowserTheme.ACCENT_GREEN_PRESSED;

        var stepNextButton = BrowserTheme.CreateToolbarButton("Step Next", 98f, onStepNext);
        var resetButton = BrowserTheme.CreateToolbarButton("Reset", 94f, onReset);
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
            MaxWidth = BrowserTheme.STEP_PANEL_WIDTH - 28f,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0xFFA198FF),
        };

        errorScroll.Add(errorText);
        errorBanner.AddRange([errorBg, errorBorder, errorScroll]);

        inner.AddRange([bg, leftBorder, stepScrollHost, actionsBar, errorBanner]);
        Add(inner);
    }

    public IReadOnlyList<StepRowControl> MainStepRows => mainStepRows;

    public bool IsErrorBannerShown => errorBanner.Alpha > 0f;

    public string ErrorBannerMessage => errorText.Text;

    public void ResetStepTracking()
        => lastSyncedStepCount = -1;

    public void SyncStepsIfNeeded(TestScene scene)
    {
        if (scene.LoadState != LoadState.Loaded)
            return;

        var currentStepCount = scene.Steps.Steps.Count + scene.Steps.TearDownSteps.Count;

        if (currentStepCount != lastSyncedStepCount)
            RebuildRows(scene);
    }

    public void RebuildRows(TestScene scene)
    {
        mainStepRows.Clear();
        tearDownStepRows.Clear();
        stepListFlow.Clear(disposeImmediately: true);

        var mainSteps = scene.Steps.Steps;

        for (var i = 0; i < mainSteps.Count; i++)
        {
            var row = new StepRowControl(mainSteps[i], i, isTearDown: false, onRunToStep);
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

    public void RefreshStep(StepStateChangedEvent e)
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

    public void ShowError(string message)
    {
        errorText.Text = message;
        errorBanner.Alpha = 1f;
        stepScrollHost.Padding = new MarginPadding(8f, 46f, 8f, 100f);
    }

    public void ClearError()
    {
        errorText.Text = string.Empty;
        errorBanner.Alpha = 0f;
        stepScrollHost.Padding = new MarginPadding(8f, 46f, 8f, 8f);
    }
}
