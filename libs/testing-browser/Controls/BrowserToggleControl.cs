using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

internal sealed class BrowserToggleControl : ClickableContainer
{
    private static readonly Color4 on_track_color = Color4.FromRgba(0x238636FF);
    private static readonly Color4 off_track_color = Color4.FromRgba(0x30363DFF);
    private static readonly Color4 hover_border_color = Color4.FromRgba(0x58A6FFFF);
    private static readonly Color4 idle_border_color = Color4.FromRgba(0x484F58FF);
    private static readonly Color4 knob_color = Color4.FromRgba(0xF0F6FCFF);

    private readonly ToggleTestStep step;
    private readonly Action<bool> onStepValueChangedAction;
    private readonly Box background;
    private readonly Box switchTrack;
    private readonly Box switchKnob;
    private readonly SpriteText stateLabel;

    public BrowserToggleControl(ToggleTestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        this.step = step;
        onStepValueChangedAction = onStepValueChanged;

        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, 28f);

        background = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22FF),
            Depth = 2f,
        };

        switchTrack = new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            X = 6f,
            Size = new Vector2(36f, 18f),
            Color = off_track_color,
            Depth = 1f,
        };

        switchKnob = new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            X = 8f,
            Size = new Vector2(14f, 14f),
            Color = knob_color,
            Depth = 0f,
        };

        stateLabel = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            X = 50f,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0xE6EDF3FF),
            Depth = 0f,
        };

        AddRangeInternal([background, switchTrack, switchKnob, stateLabel]);

        Action = toggle;
        step.ValueChanged += onStepValueChangedAction;
        refreshVisuals();
    }

    protected override void UpdateVisualState()
    {
        background.Color = IsPressed
            ? Color4.FromRgba(0x1F2937FF)
            : IsHovered
                ? Color4.FromRgba(0x21262DFF)
                : Color4.FromRgba(0x161B22FF);

        switchTrack.Color = step.Value
            ? on_track_color
            : IsHovered ? idle_border_color : off_track_color;

        if (HasFocus)
            switchTrack.Color = step.Value ? on_track_color : hover_border_color;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
            step.ValueChanged -= onStepValueChangedAction;

        base.Dispose(disposing);
    }

    private void toggle()
        => step.SetValue(!step.Value);

    private void onStepValueChanged(bool _)
        => refreshVisuals();

    private void refreshVisuals()
    {
        var value = step.Value;
        switchKnob.X = value ? 26f : 8f;
        stateLabel.Text = value ? "Enabled (True)" : "Disabled (False)";
        stateLabel.Color = value ? Color4.FromRgba(0x7EE787FF) : Color4.FromRgba(0x8B949EFF);
        UpdateVisualState();
    }
}
