using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Testing.Browser.Controls;

internal sealed class BrowserSliderControl : CompositeDrawable
{
    private readonly SliderTestStep step;
    private readonly Action<double> onStepValueChangedAction;
    private readonly SpriteText valueLabel;
    private readonly Container trackContainer;
    private readonly Box trackBox;
    private readonly Box fillBox;
    private readonly Box thumbBox;

    private bool isPointerDown;
    private bool isDragging;
    private float lastTrackWidth = -1f;

    public BrowserSliderControl(SliderTestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        this.step = step;
        onStepValueChangedAction = onStepValueChanged;

        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, 36f);

        valueLabel = new SpriteText
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x79C0FFFF),
            Text = step.FormattedValue,
            Depth = 0f,
        };

        var boundsLabel = new SpriteText
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0x8B949EFF),
            Text = $"{step.MinAsDouble:0.##} .. {step.MaxAsDouble:0.##}",
            Depth = 0f,
        };

        trackContainer = new Container
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 16f),
            Depth = 0f,
        };

        trackBox = new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 6f),
            Color = Color4.FromRgba(0x30363DFF),
            Depth = 2f,
        };

        fillBox = new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Size = new Vector2(0f, 6f),
            Color = Color4.FromRgba(0x388BFDFF),
            Depth = 1f,
        };

        thumbBox = new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.Centre,
            Size = new Vector2(10f, 14f),
            Color = Color4.FromRgba(0xF0F6FCFF),
            Depth = 0f,
        };

        trackContainer.AddRange([trackBox, fillBox, thumbBox]);
        AddRangeInternal([boundsLabel, valueLabel, trackContainer]);

        step.ValueChanged += onStepValueChangedAction;
    }

    public override bool HandlePositionalInput => true;

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();

        var trackWidth = trackContainer.DrawSize.X;

        if (!lastTrackWidth.Equals(trackWidth))
        {
            lastTrackWidth = trackWidth;
            updateIndicatorGeometry();
        }
    }

    protected override bool OnHover(HoverEvent e)
    {
        updateVisualState();
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e)
        => updateVisualState();

    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        isPointerDown = true;
        applyLocalX(e.MousePosition.X);
        updateVisualState();
        return true;
    }

    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left || !isPointerDown)
            return false;

        isDragging = true;
        applyLocalX(e.MousePosition.X);
        updateVisualState();
        return true;
    }

    protected override bool OnDrag(DragEvent e)
    {
        if (!isDragging)
            return false;

        applyLocalX(e.MousePosition.X);
        return true;
    }

    protected override void OnDragEnd(DragEndEvent e)
    {
        if (isDragging || isPointerDown)
        {
            isDragging = false;
            isPointerDown = false;
            updateVisualState();
        }
    }

    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (isDragging || isPointerDown)
        {
            isDragging = false;
            isPointerDown = false;
            updateVisualState();
        }

        return true;
    }

    protected override bool OnClick(ClickEvent e)
        => e.Button == MouseButton.Left;

    protected override bool OnScroll(ScrollEvent e)
    {
        var span = step.MaxAsDouble - step.MinAsDouble;

        if (span <= 0)
            return false;

        var delta = Math.Sign(e.ScrollDelta.Y) * Math.Max(span * 0.05, 1.0);
        if (span <= 2.0)
            delta = e.ScrollDelta.Y * 0.05;

        step.StepBy(delta);
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
            step.ValueChanged -= onStepValueChangedAction;

        base.Dispose(disposing);
    }

    private void applyLocalX(float localX)
    {
        var width = trackContainer.DrawSize.X;

        if (width <= 0f)
            return;

        var normalized = Math.Clamp(localX / width, 0f, 1f);
        step.SetNormalizedValue(normalized);
    }

    private void onStepValueChanged(double _)
    {
        valueLabel.Text = step.FormattedValue;
        updateIndicatorGeometry();
    }

    private void updateIndicatorGeometry()
    {
        var width = MathF.Max(0f, trackContainer.DrawSize.X);
        var normalized = (float)step.NormalizedValue;
        var fillWidth = width * normalized;

        fillBox.Width = fillWidth;
        thumbBox.X = Math.Clamp(fillWidth, 5f, MathF.Max(5f, width - 5f));
    }

    private void updateVisualState()
    {
        thumbBox.Color = isDragging || isPointerDown
            ? Color4.FromRgba(0x79C0FFFF)
            : IsHovered
                ? Color4.WHITE
                : Color4.FromRgba(0xF0F6FCFF);
    }
}
