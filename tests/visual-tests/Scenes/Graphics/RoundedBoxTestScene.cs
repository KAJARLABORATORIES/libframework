using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Graphics;

/// <summary>
/// Visual test verifying uniform, zero, pill-clamped, and per-corner <see cref="CornerRadius"/>,
/// solid and gradient SDF borders, anti-aliasing <see cref="RoundedBox.Smoothness"/>,
/// rotated masked containers, nested rounded masks, and corner-arc hit-testing.
/// </summary>
[TestScene(Name = "RoundedBox & Borders", Group = "Graphics")]
public sealed partial class RoundedBoxTestScene : TestScene
{
    private RoundedBox? squareBox;
    private RoundedBox? pillBox;
    private RoundedBox? showcaseRoundedBox;
    private Container? rotatedMaskedCard;
    private Container? nestedOuterCard;
    private Container? nestedInnerPill;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoundedBoxTestScene"/> class.
    /// </summary>
    public RoundedBoxTestScene()
    {
        AddStep("Build rounded masking and border showcase", () =>
        {
            Clear();

            // 1. Zero-radius square baseline vs uniform 16px rounded card.
            squareBox = new RoundedBox
            {
                Position = new Vector2(24f, 24f),
                Size = new Vector2(96f, 80f),
                CornerRadius = 0f,
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x8B949EFF),
            };

            var uniformCard = new Container
            {
                Position = new Vector2(136f, 24f),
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
                        Font = new FontUsage(size: 15f),
                    },
                ],
            };

            // 2. Pill via large CornerRadius clamping.
            pillBox = new RoundedBox
            {
                Position = new Vector2(304f, 44f),
                Size = new Vector2(140f, 40f),
                CornerRadius = float.MaxValue,
                Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x238636FF), Color4.FromRgba(0x2EA043FF)),
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x7EE787FF),
            };

            // 3. Asymmetric top-only tab + chat bubble with gradient border.
            var topTab = new RoundedBox
            {
                Position = new Vector2(462f, 24f),
                Size = new Vector2(120f, 44f),
                CornerRadius = CornerRadius.Top(18f),
                Color = Color4.FromRgba(0x30363DFF),
                BorderThickness = 2f,
                BorderColor = ColorInfo.HorizontalGradient(Color4.FromRgba(0xF778BAFF), Color4.FromRgba(0x58A6FFFF)),
            };

            showcaseRoundedBox = new RoundedBox
            {
                Position = new Vector2(600f, 24f),
                Size = new Vector2(160f, 80f),
                CornerRadius = new CornerRadius(24f, 24f, 24f, 4f),
                Color = Color4.FromRgba(0x21262DFF),
                BorderThickness = 2.5f,
                BorderColor = Color4.FromRgba(0xD2A8FFFF),
            };

            // 4. Smoothness comparison (hard 0px vs default 1px vs soft 3px).
            var hardSmoothness = new RoundedBox
            {
                Position = new Vector2(24f, 130f),
                Size = new Vector2(96f, 56f),
                CornerRadius = 18f,
                Smoothness = 0f,
                Color = Color4.FromRgba(0xF85149FF),
            };

            var defaultSmoothness = new RoundedBox
            {
                Position = new Vector2(132f, 130f),
                Size = new Vector2(96f, 56f),
                CornerRadius = 18f,
                Smoothness = 1f,
                Color = Color4.FromRgba(0x38BDF8FF),
            };

            var softSmoothness = new RoundedBox
            {
                Position = new Vector2(240f, 130f),
                Size = new Vector2(96f, 56f),
                CornerRadius = 18f,
                Smoothness = 3f,
                Color = Color4.FromRgba(0xA371F7FF),
            };

            // 5. Rotated masked container.
            rotatedMaskedCard = new Container
            {
                Position = new Vector2(420f, 185f),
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
                Position = new Vector2(520f, 130f),
                Size = new Vector2(240f, 120f),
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

            AddRange([
                squareBox,
                uniformCard,
                pillBox,
                topTab,
                showcaseRoundedBox,
                hardSmoothness,
                defaultSmoothness,
                softSmoothness,
                rotatedMaskedCard,
                nestedOuterCard,
            ]);
        });

        AddSliderStep("Corner radius", 0f, 40f, 24f, radius =>
            showcaseRoundedBox?.CornerRadius = new CornerRadius(radius, radius, radius, MathF.Min(4f, radius)));

        AddSliderStep("Border thickness", 0f, 8f, 2.5f, thickness =>
            showcaseRoundedBox?.BorderThickness = thickness);

        AddSliderStep("Smoothness", 0f, 4f, 1f, smoothness =>
            showcaseRoundedBox?.Smoothness = smoothness);

        AddAssert("Corner radii, pill clamping, and corner-arc hit-testing behave as expected", () =>
        {
            TestAssert.NotNull(squareBox);
            TestAssert.NotNull(pillBox);
            TestAssert.NotNull(nestedOuterCard);
            TestAssert.NotNull(nestedInnerPill);
            TestAssert.NotNull(rotatedMaskedCard);
            TestAssert.NotNull(showcaseRoundedBox);

            TestAssert.False(squareBox.CornerRadius.HasRounding);
            TestAssert.True(pillBox.CornerRadius.HasRounding);

            // Square box accepts input near its sharp top-left corner.
            var squareCorner = squareBox.ToScreenSpace(new Vector2(2f, 2f));
            TestAssert.True(squareBox.ReceivePositionalInputAt(squareCorner));

            // Pill box rejects input outside its 20px-radius semi-circular end cap.
            var pillCorner = pillBox.ToScreenSpace(new Vector2(2f, 2f));
            var pillCenter = pillBox.ToScreenSpace(pillBox.DrawSize * 0.5f);
            TestAssert.False(pillBox.ReceivePositionalInputAt(pillCorner));
            TestAssert.True(pillBox.ReceivePositionalInputAt(pillCenter));

            // Top-left corner outside 28px arc on nestedOuterCard must not accept positional input.
            var outerTopLeft = nestedOuterCard.ToScreenSpace(new Vector2(2f, 2f));
            var outerCenter = nestedOuterCard.ToScreenSpace(nestedOuterCard.DrawSize * 0.5f);
            TestAssert.False(nestedOuterCard.ReceivePositionalInputAt(outerTopLeft));
            TestAssert.True(nestedOuterCard.ReceivePositionalInputAt(outerCenter));

            // Asymmetric chat bubble rejects top-left (24px arc) but accepts sharp bottom-left (4px arc at (2, 78)).
            var boxTopLeft = showcaseRoundedBox.ToScreenSpace(new Vector2(2f, 2f));
            var boxBottomLeft = showcaseRoundedBox.ToScreenSpace(new Vector2(3f, showcaseRoundedBox.DrawSize.Y - 3f));
            var boxCenter = showcaseRoundedBox.ToScreenSpace(showcaseRoundedBox.DrawSize * 0.5f);
            TestAssert.False(showcaseRoundedBox.ReceivePositionalInputAt(boxTopLeft));
            TestAssert.True(showcaseRoundedBox.ReceivePositionalInputAt(boxBottomLeft));
            TestAssert.True(showcaseRoundedBox.ReceivePositionalInputAt(boxCenter));
        });
    }
}
