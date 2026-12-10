using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test verifying container padding, anchoring, and auto-sizing geometry.
/// </summary>
[TestScene(Name = "Anchoring & Layout", Group = "Scene")]
public sealed partial class SceneAnchoringLayoutScene : TestScene
{
    private Container? stage;
    private Box? borderBox;
    private Box? centerBox;
    private Box? cornerBox;

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneAnchoringLayoutScene"/> class.
    /// </summary>
    public SceneAnchoringLayoutScene()
    {
        AddStep("Build anchored stage", () =>
        {
            Clear();

            stage = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(360f, 240f),
                Padding = MarginPadding.All(16f),
            };

            borderBox = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x1F6FEBFF),
                Alpha = 0.25f,
                Depth = 2f,
            };

            centerBox = new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(96f, 64f),
                Color = Color4.FromRgba(0x38BDF8FF),
                Depth = 0f,
            };

            cornerBox = new Box
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Size = new Vector2(40f, 40f),
                Color = Color4.FromRgba(0x3FB950FF),
                Depth = 1f,
            };

            stage.Add(borderBox);
            stage.Add(centerBox);
            stage.Add(cornerBox);
            Add(stage);
        });

        AddToggleStep("Show backdrop tint", enabled => borderBox?.Alpha = enabled ? 0.6f : 0.25f, initialValue: false);

        AddSliderStep("Center box width", 48, 240, 96, width => centerBox?.Width = width);

        AddAssert("Center box aligns with stage center", () =>
        {
            TestAssert.NotNull(stage);
            TestAssert.NotNull(centerBox);
            TestAssert.True(Vector2.Distance(stage.ScreenSpaceDrawQuad.Center, centerBox.ScreenSpaceDrawQuad.Center) < 0.05f);
        });

        AddAssert("Corner box respects 16px bottom-right padding", () =>
        {
            TestAssert.NotNull(stage);
            TestAssert.NotNull(cornerBox);
            var stageQuad = stage.ScreenSpaceDrawQuad;
            var cornerQuad = cornerBox.ScreenSpaceDrawQuad;
            TestAssert.True(MathF.Abs(stageQuad.BottomRight.X - cornerQuad.BottomRight.X - 16f) < 0.5f);
            TestAssert.True(MathF.Abs(stageQuad.BottomRight.Y - cornerQuad.BottomRight.Y - 16f) < 0.5f);
        });
    }
}
