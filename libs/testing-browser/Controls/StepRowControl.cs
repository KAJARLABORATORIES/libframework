using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

internal sealed class StepRowControl : ClickableContainer
{
    private static readonly Color4 bg_idle = Color4.FromRgba(0x161B22FF);
    private static readonly Color4 bg_hover = Color4.FromRgba(0x21262DFF);
    private static readonly Color4 bg_pressed = Color4.FromRgba(0x1F2937FF);

    private static readonly Color4 color_pending = Color4.FromRgba(0x6E7681FF);
    private static readonly Color4 color_running = Color4.FromRgba(0xD29922FF);
    private static readonly Color4 color_passed = Color4.FromRgba(0x3FB950FF);
    private static readonly Color4 color_failed = Color4.FromRgba(0xF85149FF);
    private static readonly Color4 color_skipped = Color4.FromRgba(0x484F58FF);
    private static readonly Color4 color_teardown = Color4.FromRgba(0xA371F7FF);

    private readonly TestStep step;
    private readonly Box background;
    private readonly Box accentBar;
    private readonly SpriteText statusLabel;
    private readonly FillFlowContainer contentFlow;

    private float lastHeight = -1f;

    public StepRowControl(TestStep step, int displayIndex, bool isTearDown, Action<int>? onStepActivated)
    {
        ArgumentNullException.ThrowIfNull(step);

        this.step = step;
        StepIndex = displayIndex;
        IsTearDown = isTearDown;

        RelativeSizeAxes = Axes.X;
        Width = 1f;
        AutoSizeAxes = Axes.Y;

        background = new Box
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 36f),
            Color = bg_idle,
            Depth = 2f,
        };

        accentBar = new Box
        {
            Size = new Vector2(4f, 36f),
            Color = isTearDown ? color_teardown : color_pending,
            Depth = 1f,
        };

        contentFlow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding(12f, 6f, 10f, 6f),
            Spacing = new Vector2(0f, 4f),
            Depth = 0f,
        };

        var headerRow = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 16f),
        };

        var prefixLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Font = new FontUsage(size: 12f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x8B949EFF),
            Text = isTearDown ? $"TD #{displayIndex + 1}" : $"#{displayIndex + 1}",
        };

        statusLabel = new SpriteText
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            Font = new FontUsage(size: 11f, weight: "SemiBold"),
            Color = color_pending,
            Text = "PENDING",
        };

        headerRow.AddRange([prefixLabel, statusLabel]);

        var descriptionLabel = new SpriteText
        {
            AllowMultiline = true,
            MaxWidth = 266f,
            Font = new FontUsage(size: 13f),
            Color = Color4.FromRgba(0xE6EDF3FF),
            Text = step.Description,
        };

        contentFlow.AddRange([headerRow, descriptionLabel]);

        if (step is ToggleTestStep toggleStep)
        {
            ToggleControl = new BrowserToggleControl(toggleStep);
            contentFlow.Add(ToggleControl);
        }
        else if (step is SliderTestStep sliderStep)
        {
            SliderControl = new BrowserSliderControl(sliderStep);
            contentFlow.Add(SliderControl);
        }

        AddRangeInternal([background, accentBar, contentFlow]);

        if (isTearDown || onStepActivated is null)
        {
            Enabled.Value = false;
        }
        else
        {
            Action = () => onStepActivated(StepIndex);
        }

        RefreshStatus();
    }

    public int StepIndex { get; }

    public bool IsTearDown { get; }

    internal BrowserToggleControl? ToggleControl { get; }

    internal BrowserSliderControl? SliderControl { get; }

    public void RefreshStatus()
    {
        var status = step.Status;
        var accent = getStatusColor(status, IsTearDown);

        accentBar.Color = accent;
        statusLabel.Color = accent;
        statusLabel.Text = status switch
        {
            StepStatus.Pending => IsTearDown ? "TEARDOWN" : "PENDING",
            StepStatus.Running => "RUNNING",
            StepStatus.Passed => "PASSED",
            StepStatus.Failed => "FAILED",
            StepStatus.Skipped => "SKIPPED",
            _ => "PENDING",
        };
    }

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();

        var height = MathF.Max(28f, contentFlow.DrawSize.Y);

        if (!lastHeight.Equals(height))
        {
            lastHeight = height;
            background.Height = height;
            accentBar.Height = height;
        }
    }

    protected override void UpdateVisualState()
    {
        if (!Enabled.Value)
        {
            background.Color = bg_idle;
            return;
        }

        background.Color = IsPressed
            ? bg_pressed
            : IsHovered
                ? bg_hover
                : bg_idle;
    }

    private static Color4 getStatusColor(StepStatus status, bool isTearDown)
        => status switch
        {
            StepStatus.Running => color_running,
            StepStatus.Passed => color_passed,
            StepStatus.Failed => color_failed,
            StepStatus.Skipped => color_skipped,
            _ => isTearDown ? color_teardown : color_pending,
        };
}
