using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Top browser toolbar displaying active scene status, clock controls, and mode toggles.
/// </summary>
internal sealed class BrowserToolbar : Container
{
    private readonly SpriteText activeSceneTitle;
    private readonly SpriteText activeStatusLabel;
    private readonly SpriteText clockTimeLabel;
    private readonly Button playPauseButton;
    private readonly Button rateButton;
    private readonly Button autoRunButton;
    private readonly Button liveInputButton;
    private readonly Button backdropButton;

    private long lastDisplayedDeciseconds = long.MinValue;

    public BrowserToolbar(
        string initialRateLabel,
        Action onPlayPause,
        Action onStepClock,
        Action onCycleRate,
        Action onToggleAutoRun,
        Action onToggleLiveInput,
        Action onToggleBackdrop)
    {
        ArgumentNullException.ThrowIfNull(onPlayPause);
        ArgumentNullException.ThrowIfNull(onStepClock);
        ArgumentNullException.ThrowIfNull(onCycleRate);
        ArgumentNullException.ThrowIfNull(onToggleAutoRun);
        ArgumentNullException.ThrowIfNull(onToggleLiveInput);
        ArgumentNullException.ThrowIfNull(onToggleBackdrop);

        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, BrowserTheme.TOOLBAR_HEIGHT);
        Depth = 0f;

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = BrowserTheme.PANEL_BG,
            Depth = 2f,
        };

        var bottomBorder = new Box
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 1f),
            Color = BrowserTheme.BORDER_COLOR,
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
            Color = BrowserTheme.TEXT_PRIMARY,
            Text = "No scene selected",
        };

        activeStatusLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = BrowserTheme.TEXT_MUTED,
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
            Color = BrowserTheme.TEXT_MUTED,
            Text = "0 ms",
        };

        playPauseButton = BrowserTheme.CreateToolbarButton("Pause", 64f, onPlayPause);
        var stepClockButton = BrowserTheme.CreateToolbarButton("+16ms", 64f, onStepClock);
        rateButton = BrowserTheme.CreateToolbarButton(initialRateLabel, 54f, onCycleRate);
        autoRunButton = BrowserTheme.CreateToolbarButton("Auto: ON", 84f, onToggleAutoRun);
        liveInputButton = BrowserTheme.CreateToolbarButton("Live: OFF", 84f, onToggleLiveInput);
        backdropButton = BrowserTheme.CreateToolbarButton("Bg: Dark", 76f, onToggleBackdrop);

        rightControls.AddRange([
            clockTimeLabel,
            playPauseButton,
            stepClockButton,
            rateButton,
            autoRunButton,
            liveInputButton,
            backdropButton,
        ]);

        AddRange([bg, bottomBorder, leftInfo, rightControls]);
    }

    public void SetActiveSceneTitle(string title)
        => activeSceneTitle.Text = title;

    public void ResetClockDisplay()
        => lastDisplayedDeciseconds = long.MinValue;

    public void UpdateClockTime(double currentTimeMs)
    {
        var deciseconds = (long)Math.Round(currentTimeMs / 100.0);

        if (deciseconds == lastDisplayedDeciseconds)
            return;

        lastDisplayedDeciseconds = deciseconds;
        clockTimeLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{currentTimeMs:F0} ms");
    }

    public void SetClockRunning(bool isRunning)
        => playPauseButton.Text = isRunning ? "Pause" : "Play";

    public void SetRateLabel(string label)
        => rateButton.Text = label;

    public void SetToggleStates(
        bool autoRunOnSelect,
        bool supportsManualInput,
        bool liveInputEnabled,
        bool useContrastBackdrop)
    {
        autoRunButton.Text = autoRunOnSelect ? "Auto: ON" : "Auto: OFF";
        autoRunButton.BackgroundColor = autoRunOnSelect
            ? BrowserTheme.ACCENT_BLUE
            : BrowserTheme.BUTTON_IDLE_BG;

        liveInputButton.Enabled.Value = supportsManualInput;
        liveInputButton.Text = liveInputEnabled ? "Live: ON" : "Live: OFF";
        liveInputButton.BackgroundColor = supportsManualInput && liveInputEnabled
            ? BrowserTheme.ACCENT_GREEN
            : BrowserTheme.BUTTON_IDLE_BG;

        backdropButton.Text = useContrastBackdrop ? "Bg: Light" : "Bg: Dark";
    }

    public void SetRunnerState(StepRunnerState? state)
    {
        switch (state)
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
                activeStatusLabel.Color = BrowserTheme.TEXT_MUTED;
                break;
        }
    }
}
