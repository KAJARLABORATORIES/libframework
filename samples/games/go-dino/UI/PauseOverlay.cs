using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.GoDino.UI;

/// <summary>
/// Modal pause overlay offering Resume, Restart, and Back to Title actions.
/// </summary>
internal sealed class PauseOverlay : Container
{
    public PauseOverlay(Action onResume, Action onRestart, Action onReturnToTitle)
    {
        ArgumentNullException.ThrowIfNull(onResume);
        ArgumentNullException.ThrowIfNull(onRestart);
        ArgumentNullException.ThrowIfNull(onReturnToTitle);

        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
        Alpha = 0f;

        var dim = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x0B0F17AA),
            Depth = 10f,
        };

        var card = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(480f, 340f),
        };

        var cardBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22F2),
            Depth = 5f,
        };

        var flow = new FillFlowContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            Width = 420f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 18f),
        };

        var heading = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "PAUSED",
            Font = FontUsage.DEFAULT.With(size: 42f, weight: "Bold"),
            Color = Color4.WHITE,
        };

        var resumeButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(320f, 52f),
            Text = "Resume [P / Esc]",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x238636FF),
            HoverColor = Color4.FromRgba(0x2EA043FF),
            PressedColor = Color4.FromRgba(0x196C2EFF),
            Action = onResume,
        };

        var restartButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(320f, 52f),
            Text = "Restart Run [R]",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold"),
            Action = onRestart,
        };

        var titleButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(320f, 52f),
            Text = "Back to Title",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x30363DFF),
            HoverColor = Color4.FromRgba(0x484F58FF),
            PressedColor = Color4.FromRgba(0x21262DFF),
            Action = onReturnToTitle,
        };

        flow.AddRange([heading, resumeButton, restartButton, titleButton]);
        card.AddRange([cardBg, flow]);
        AddRange([dim, card]);
    }

    public void Show()
    {
        this.ClearTransforms();
        this.FadeTo(1f, 140.0, Easing.OutCubic);
    }

    public void Hide(bool immediate = false)
    {
        this.ClearTransforms();
        if (immediate)
            Alpha = 0f;
        else
            this.FadeTo(0f, 120.0, Easing.OutCubic);
    }
}
