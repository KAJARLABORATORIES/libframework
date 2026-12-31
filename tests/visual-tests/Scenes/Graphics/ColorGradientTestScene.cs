using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Graphics;

/// <summary>
/// Visual test verifying solid, horizontal, vertical, four-corner, hierarchical, text, and animated
/// <see cref="ColorInfo"/> gradients.
/// </summary>
[TestScene(Name = "Color Gradients", Group = "Graphics")]
public sealed partial class ColorGradientTestScene : TestScene
{
    private Box? solidCard;
    private Box? horizontalCard;
    private Box? animatedGradientBox;
    private Box? nestedChildBox;
    private SpriteText? gradientLabel;

    /// <summary>
    /// Initializes a new instance of the <see cref="ColorGradientTestScene"/> class.
    /// </summary>
    public ColorGradientTestScene()
    {
        AddStep("Build gradient showcase", () =>
        {
            Clear();

            solidCard = new Box
            {
                Position = new Vector2(32f, 32f),
                Size = new Vector2(120f, 80f),
                Color = Color4.FromRgba(0x38BDF8FF),
            };

            horizontalCard = new Box
            {
                Position = new Vector2(172f, 32f),
                Size = new Vector2(160f, 80f),
                Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0xFF5F6DFF), Color4.FromRgba(0xFFC371FF)),
            };

            var verticalCard = new Box
            {
                Position = new Vector2(352f, 32f),
                Size = new Vector2(160f, 80f),
                Color = ColorInfo.VerticalGradient(Color4.FromRgba(0x36D1DCFF), Color4.FromRgba(0x5B86E5FF)),
            };

            var fourCornerCard = new Box
            {
                Position = new Vector2(532f, 32f),
                Size = new Vector2(160f, 80f),
                Color = new ColorInfo(
                    Color4.FromRgba(0xFF0080FF),
                    Color4.FromRgba(0xFF8C00FF),
                    Color4.FromRgba(0x40E0D0FF),
                    Color4.FromRgba(0x8A2BE2FF)),
            };

            var nestedParent = new Container
            {
                Position = new Vector2(32f, 136f),
                Size = new Vector2(280f, 100f),
                Color = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE),
            };

            nestedChildBox = new Box
            {
                Position = new Vector2(70f, 16f),
                Size = new Vector2(140f, 68f),
                Color = Color4.WHITE,
            };
            nestedParent.Add(nestedChildBox);

            animatedGradientBox = new Box
            {
                Position = new Vector2(340f, 136f),
                Size = new Vector2(280f, 100f),
                Color = ColorInfo.HorizontalGradient(Color4.RED, Color4.YELLOW),
            };

            gradientLabel = new SpriteText
            {
                Position = new Vector2(32f, 260f),
                Text = "Per-Corner ColorInfo Gradients",
                Font = new FontUsage(size: 28f, weight: "Bold"),
                Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x58A6FFFF), Color4.FromRgba(0xF778BAFF)),
                Shadow = true,
            };

            AddRange([solidCard, horizontalCard, verticalCard, fourCornerCard, nestedParent, animatedGradientBox, gradientLabel]);
        });

        AddToggleStep("Invert horizontal gradient", inverted =>
        {
            if (horizontalCard is null)
                return;

            horizontalCard.Color = inverted
                ? ColorInfo.HorizontalGradient(Color4.FromRgba(0xFFC371FF), Color4.FromRgba(0xFF5F6DFF))
                : ColorInfo.HorizontalGradient(Color4.FromRgba(0xFF5F6DFF), Color4.FromRgba(0xFFC371FF));
        });

        AddStep("Animate gradient with FadeColor(ColorInfo)", () =>
        {
            TestAssert.NotNull(animatedGradientBox);

            animatedGradientBox.FadeColor(
                ColorInfo.VerticalGradient(Color4.CYAN, Color4.MAGENTA),
                200.0,
                Easing.InOutCubic);
        });

        AddWaitTimeStep("Advance gradient animation (220 ms)", 220.0);

        AddUntilStep("Wait until gradient animation finishes", () => animatedGradientBox is not null && !animatedGradientBox.HasTransforms, timeoutMs: 2000.0);

        AddAssert("Solid, hierarchical child, text, and animated gradients hold expected values", () =>
        {
            TestAssert.NotNull(solidCard);
            TestAssert.NotNull(nestedChildBox);
            TestAssert.NotNull(animatedGradientBox);
            TestAssert.NotNull(gradientLabel);

            TestAssert.True(solidCard.DrawColorInfo.HasSingleColor);

            var inherited = nestedChildBox.DrawColorInfo.Color;
            TestAssert.False(inherited.HasSingleColor);
            TestAssert.True(MathF.Abs(inherited.TopLeft.R - 0.75f) < 0.01f);
            TestAssert.True(MathF.Abs(inherited.TopRight.B - 0.75f) < 0.01f);

            var target = ColorInfo.VerticalGradient(Color4.CYAN, Color4.MAGENTA);
            TestAssert.Equal(target, animatedGradientBox.Color);
            TestAssert.False(gradientLabel.DrawColorInfo.HasSingleColor);
        });
    }
}
