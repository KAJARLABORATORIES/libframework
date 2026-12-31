using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Graphics;

/// <summary>
/// Visual test verifying <see cref="EdgeEffectParameters"/> on <see cref="CompositeDrawable"/>:
/// elevated drop shadows, additive neon/focus glows, <see cref="EdgeEffectType.None"/> toggling,
/// hollow shadows on translucent panels, asymmetric per-corner radii, rotated glows, and ancestor-masked clipping.
/// </summary>
[TestScene(Name = "Edge Effects", Group = "Graphics")]
public sealed partial class EdgeEffectTestScene : TestScene
{
    private Container? elevatedCard;
    private Container? glowCard;
    private Container? hollowTranslucentPanel;
    private Container? asymmetricCard;
    private Container? rotatedShadowCard;

    /// <summary>
    /// Initializes a new instance of the <see cref="EdgeEffectTestScene"/> class.
    /// </summary>
    public EdgeEffectTestScene()
    {
        AddStep("Build edge effects showcase", () =>
        {
            Clear();

            // Light surface backdrop behind the first row so drop shadows and hollow mode are clearly visible.
            var lightBackdrop = new RoundedBox
            {
                Position = new Vector2(16f, 16f),
                Size = new Vector2(680f, 150f),
                CornerRadius = 16f,
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            // 1. Elevated card with soft drop shadow.
            elevatedCard = new Container
            {
                Position = new Vector2(44f, 44f),
                Size = new Vector2(180f, 92f),
                Masking = true,
                CornerRadius = 14f,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Color = Color4.BLACK.WithAlpha(0.35f),
                    Radius = 18f,
                    Offset = new Vector2(0f, 6f),
                },
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.WHITE,
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Elevated Card",
                        Color = Color4.FromRgba(0x1F2328FF),
                        Font = new FontUsage(size: 16f, weight: "SemiBold"),
                    },
                ],
            };

            // 2. Hollow drop shadow on translucent frosted panel (no dark tint bleeding inside).
            hollowTranslucentPanel = new Container
            {
                Position = new Vector2(262f, 44f),
                Size = new Vector2(190f, 92f),
                Masking = true,
                CornerRadius = 18f,
                BorderThickness = 1.5f,
                BorderColor = Color4.WHITE.WithAlpha(0.8f),
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Color = Color4.FromRgba(0x0969DA99),
                    Radius = 16f,
                    Offset = new Vector2(4f, 8f),
                    Hollow = true,
                },
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.WHITE.WithAlpha(0.35f),
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Hollow Translucent",
                        Color = Color4.FromRgba(0x0A3069FF),
                        Font = new FontUsage(size: 15f, weight: "SemiBold"),
                    },
                ],
            };

            // 3. Asymmetric per-corner radius shadow (chat bubble).
            asymmetricCard = new Container
            {
                Position = new Vector2(490f, 44f),
                Size = new Vector2(180f, 92f),
                Masking = true,
                CornerRadius = new CornerRadius(24f, 24f, 24f, 4f),
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Color = Color4.BLACK.WithAlpha(0.4f),
                    Radius = 14f,
                    Offset = new Vector2(2f, 5f),
                },
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = ColorInfo.HorizontalGradient(Color4.FromRgba(0x0969DAFF), Color4.FromRgba(0x8250DFFF)),
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Asymmetric Shadow",
                        Font = new FontUsage(size: 15f, weight: "SemiBold"),
                    },
                ],
            };

            // Dark surface backdrop for additive neon / focus glows.
            var darkBackdrop = new RoundedBox
            {
                Position = new Vector2(16f, 184f),
                Size = new Vector2(680f, 170f),
                CornerRadius = 16f,
                Color = Color4.FromRgba(0x0D1117FF),
                BorderThickness = 1f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            // 4. Additive neon / focus glow (pill shape via float.MaxValue clamping).
            glowCard = new Container
            {
                Position = new Vector2(48f, 232f),
                Size = new Vector2(180f, 64f),
                Masking = true,
                CornerRadius = float.MaxValue,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x58A6FFFF),
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Glow,
                    Color = Color4.FromRgba(0x388BFD99),
                    Radius = 24f,
                    Hollow = true,
                },
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22CC),
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Focus Glow Pill",
                        Font = new FontUsage(size: 15f, weight: "SemiBold"),
                    },
                ],
            };

            // 5. Rotated card with magenta glow.
            rotatedShadowCard = new Container
            {
                Position = new Vector2(360f, 268f),
                Origin = Anchor.Centre,
                Size = new Vector2(140f, 68f),
                Rotation = -12f,
                Masking = true,
                CornerRadius = 14f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0xF778BAFF),
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Glow,
                    Color = Color4.FromRgba(0xDB61A2AA),
                    Radius = 22f,
                },
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x21262DFF),
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Rotated Glow",
                        Font = new FontUsage(size: 14f, weight: "SemiBold"),
                    },
                ],
            };

            // 6. Ancestor-masked container clipping a child glow.
            var clippedGlowHost = new Container
            {
                Position = new Vector2(480f, 212f),
                Size = new Vector2(190f, 114f),
                Masking = true,
                CornerRadius = 22f,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x3FB950FF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                    },
                    new Container
                    {
                        Position = new Vector2(-18f, 24f),
                        Size = new Vector2(160f, 66f),
                        Masking = true,
                        CornerRadius = 16f,
                        EdgeEffect = new EdgeEffectParameters
                        {
                            Type = EdgeEffectType.Glow,
                            Color = Color4.FromRgba(0x3FB950BB),
                            Radius = 24f,
                        },
                        Children =
                        [
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Size = Vector2.One,
                                Color = Color4.FromRgba(0x238636FF),
                            },
                            new SpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = "Clipped Glow",
                                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                            },
                        ],
                    },
                ],
            };

            AddRange([
                lightBackdrop,
                elevatedCard,
                hollowTranslucentPanel,
                asymmetricCard,
                darkBackdrop,
                glowCard,
                rotatedShadowCard,
                clippedGlowHost,
            ]);
        });

        AddSliderStep("Shadow radius", 0f, 36f, 18f, radius =>
        {
            if (elevatedCard is { } card)
                card.EdgeEffect = card.EdgeEffect with { Radius = radius };
        });

        AddSliderStep("Shadow Y offset", -16f, 24f, 6f, offsetY =>
        {
            if (elevatedCard is { } card)
                card.EdgeEffect = card.EdgeEffect with { Offset = new Vector2(0f, offsetY) };
        });

        AddToggleStep("Hollow shadow mode", hollow =>
        {
            if (hollowTranslucentPanel is { } panel)
                panel.EdgeEffect = panel.EdgeEffect with { Hollow = hollow };
        }, initialValue: true);

        AddStep("Switch elevated card between None and Shadow", () =>
        {
            TestAssert.NotNull(elevatedCard);
            elevatedCard.EdgeEffect = elevatedCard.EdgeEffect with { Type = EdgeEffectType.None };
            TestAssert.Equal(EdgeEffectType.None, elevatedCard.EdgeEffect.Type);
            elevatedCard.EdgeEffect = elevatedCard.EdgeEffect with { Type = EdgeEffectType.Shadow };
        });

        AddAssert("Edge effects configured with Shadow, Glow, and Hollow modes", () =>
        {
            TestAssert.NotNull(elevatedCard);
            TestAssert.NotNull(glowCard);
            TestAssert.NotNull(hollowTranslucentPanel);
            TestAssert.NotNull(asymmetricCard);
            TestAssert.NotNull(rotatedShadowCard);

            TestAssert.Equal(EdgeEffectType.Shadow, elevatedCard.EdgeEffect.Type);
            TestAssert.Equal(EdgeEffectType.Glow, glowCard.EdgeEffect.Type);
            TestAssert.True(hollowTranslucentPanel.EdgeEffect.Hollow);
            TestAssert.True(asymmetricCard.CornerRadius.TopLeft > asymmetricCard.CornerRadius.BottomLeft);
            TestAssert.True(MathF.Abs(rotatedShadowCard.Rotation + 12f) < 0.01f);
        });
    }
}
