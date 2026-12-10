using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Samples.GoDino.UI;

/// <summary>
/// Displayed when the Dino collides with an obstacle, showing the final score and restart controls.
/// </summary>
internal sealed class GameOverOverlay : Container
{
    private readonly Container card;
    private readonly SpriteText summaryLabel;
    private readonly SpriteText recordBadge;

    public GameOverOverlay(Action onRestart, Action onReturnToTitle)
    {
        ArgumentNullException.ThrowIfNull(onRestart);
        ArgumentNullException.ThrowIfNull(onReturnToTitle);

        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
        Alpha = 0f;

        var dim = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x0B0F1788),
            Depth = 10f,
        };

        card = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(560f, 360f),
        };

        var cardBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x161B22F5),
            Depth = 5f,
        };

        var flow = new FillFlowContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            Width = 500f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 16f),
        };

        var title = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "G A M E   O V E R",
            Font = FontUsage.DEFAULT.With(size: 42f, weight: "Bold"),
            Color = Color4.FromRgba(0xF85149FF),
        };

        summaryLabel = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "SCORE 00000  |  BEST 00000",
            Font = FontUsage.DEFAULT.With(size: 24f, weight: "SemiBold", fixedWidth: true),
            Color = Color4.FromRgba(0xE6EDF3FF),
        };

        recordBadge = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "NEW HIGH SCORE!",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "Bold"),
            Color = Color4.FromRgba(0xF2CC60FF),
            Alpha = 0f,
        };

        var restartButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(360f, 54f),
            Text = "Play Again [Space / R]",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x238636FF),
            HoverColor = Color4.FromRgba(0x2EA043FF),
            PressedColor = Color4.FromRgba(0x196C2EFF),
            Action = onRestart,
        };

        var titleButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(360f, 48f),
            Text = "Title Screen",
            Font = FontUsage.DEFAULT.With(size: 20f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x30363DFF),
            HoverColor = Color4.FromRgba(0x484F58FF),
            PressedColor = Color4.FromRgba(0x21262DFF),
            Action = onReturnToTitle,
        };

        flow.AddRange([title, summaryLabel, recordBadge, restartButton, titleButton]);
        card.AddRange([cardBg, flow]);
        AddRange([dim, card]);
    }

    public void Show(int score, int highScore, bool isNewRecord)
    {
        summaryLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"SCORE {Math.Clamp(score, 0, 99999):D5}  |  BEST {Math.Clamp(highScore, 0, 99999):D5}");
        recordBadge.Alpha = isNewRecord ? 1f : 0f;

        this.ClearTransforms();
        card.ClearTransforms();
        card.Scale = new Vector2(0.92f);
        this.FadeTo(1f, 180.0, Easing.OutCubic);
        card.ScaleTo(1f, 220.0, Easing.OutBack);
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
