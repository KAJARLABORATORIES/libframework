using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test showcasing uniform and per-corner <see cref="CornerRadius"/>, native SDF borders,
/// anti-aliasing smoothness, rotated masked containers, nested rounded masks, and <see cref="RoundedBox"/>.
/// </summary>
[TestScene(Name = "Rounded Masking & Borders", Group = "Graphics")]
public sealed partial class RoundedMaskingAndBordersScene : TestScene
{
    private Container? nestedOuterCard;
    private Container? nestedInnerPill;
    private Container? rotatedMaskedCard;
    private RoundedBox? showcaseRoundedBox;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoundedMaskingAndBordersScene"/> class.
    /// </summary>
    public RoundedMaskingAndBordersScene()
    {
        AddStep("Build rounded masking and border showcase", () =>
        {
            Clear();

            // 1. Uniform rounded card with solid border.
            var uniformCard = new Container
            {
                Position = new Vector2(24f, 24f),
                Size = new Vector2(150f, 80f),
                Masking = true,
                CornerRadius = 16f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x58A6FFFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = ColorInfo.VerticalGradient(Color4.FromRgba(0x1F2937FF), Color4.FromRgba(0x111827FF)),
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Uniform 16px",
                        Font = new FontUsage(size: 16f),
                    },
                ],
            };

            // 2. Pill via large CornerRadius clamping.
            var pill = new RoundedBox
            {
                Position = new Vector2(196f, 44f),
                Size = new Vector2(140f, 40f),
                CornerRadius = float.MaxValue,
                Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x238636FF), Color4.FromRgba(0x2EA043FF)),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x7EE787FF),
            };

            // 3. Asymmetric top-only tab + chat bubble with gradient border.
            var topTab = new RoundedBox
            {
                Position = new Vector2(358f, 24f),
                Size = new Vector2(130f, 44f),
                CornerRadius = CornerRadius.Top(18f),
                Color = Color4.FromRgba(0x30363DFF),
                BorderThickness = 2f,
                BorderColor = ColorInfo.HorizontalGradient(Color4.FromRgba(0xF778BAFF), Color4.FromRgba(0x58A6FFFF)),
            };

            showcaseRoundedBox = new RoundedBox
            {
                Position = new Vector2(510f, 24f),
                Size = new Vector2(160f, 80f),
                CornerRadius = new CornerRadius(24f, 24f, 24f, 4f),
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 2.5f,
                BorderColor = Color4.FromRgba(0xD2A8FFFF),
            };

            // 4. Smoothness comparison (hard 0px vs crisp 1px vs soft 3px).
            var hardSmoothness = new RoundedBox
            {
                Position = new Vector2(24f, 130f),
                Size = new Vector2(96f, 56f),
                CornerRadius = 18f,
                Smoothness = 0f,
                Color = Color4.FromRgba(0xF85149FF),
            };

            var softSmoothness = new RoundedBox
            {
                Position = new Vector2(136f, 130f),
                Size = new Vector2(96f, 56f),
                CornerRadius = 18f,
                Smoothness = 3f,
                Color = Color4.FromRgba(0xA371F7FF),
            };

            // 5. Rotated masked container.
            rotatedMaskedCard = new Container
            {
                Position = new Vector2(330f, 185f),
                Origin = Anchor.Centre,
                Size = new Vector2(120f, 70f),
                Rotation = 18f,
                Masking = true,
                CornerRadius = 14f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0xF0883EFF),
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x3B82F6FF), Color4.FromRgba(0xEC4899FF)),
                },
            };

            // 6. Nested rounded masks clipping inner rounded pill and MSDF text.
            nestedOuterCard = new Container
            {
                Position = new Vector2(440f, 130f),
                Size = new Vector2(230f, 120f),
                Masking = true,
                CornerRadius = 28f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x8B949EFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                    },
                    nestedInnerPill = new Container
                    {
                        Position = new Vector2(-20f, 24f),
                        Size = new Vector2(200f, 72f),
                        Masking = true,
                        CornerRadius = 20f,
                        BorderThickness = 2f,
                        BorderColor = Color4.FromRgba(0x58A6FFFF),
                        Children =
                        [
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Size = Vector2.One,
                                Color = Color4.FromRgba(0x1F6FEBFF),
                            },
                            new SpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = "Nested Rounded Mask",
                                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                            },
                        ],
                    },
                ],
            };

            AddRange([uniformCard, pill, topTab, showcaseRoundedBox, hardSmoothness, softSmoothness, rotatedMaskedCard, nestedOuterCard]);
        });

        AddSliderStep("Corner radius", 0f, 40f, 24f, radius =>
            showcaseRoundedBox?.CornerRadius = new CornerRadius(radius, radius, radius, MathF.Min(4f, radius)));

        AddAssert("Rounded containers and RoundedBox configured and hit-testing respects corner arcs", () =>
        {
            TestAssert.NotNull(nestedOuterCard);
            TestAssert.NotNull(nestedInnerPill);
            TestAssert.NotNull(rotatedMaskedCard);
            TestAssert.NotNull(showcaseRoundedBox);

            // Top-left corner outside 28px arc on nestedOuterCard must not accept positional input.
            var outerTopLeft = nestedOuterCard.ToScreenSpace(new Vector2(2f, 2f));
            var outerCenter = nestedOuterCard.ToScreenSpace(nestedOuterCard.DrawSize * 0.5f);
            TestAssert.False(nestedOuterCard.ReceivePositionalInputAt(outerTopLeft));
            TestAssert.True(nestedOuterCard.ReceivePositionalInputAt(outerCenter));

            // Top-left corner outside 24px arc on showcaseRoundedBox must not accept positional input.
            var boxTopLeft = showcaseRoundedBox.ToScreenSpace(new Vector2(2f, 2f));
            var boxCenter = showcaseRoundedBox.ToScreenSpace(showcaseRoundedBox.DrawSize * 0.5f);
            TestAssert.False(showcaseRoundedBox.ReceivePositionalInputAt(boxTopLeft));
            TestAssert.True(showcaseRoundedBox.ReceivePositionalInputAt(boxCenter));
        });
    }
}
