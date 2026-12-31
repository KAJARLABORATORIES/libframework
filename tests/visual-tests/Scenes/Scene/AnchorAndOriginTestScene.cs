using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Scene;

/// <summary>
/// Visual test verifying all 9 <see cref="Anchor"/> / <see cref="Drawable.Origin"/> combinations,
/// <see cref="Drawable.RelativeSizeAxes"/>, <see cref="Drawable.RelativePositionAxes"/>,
/// asymmetric <see cref="CompositeDrawable.Padding"/>, and <see cref="Drawable.Margin"/>.
/// </summary>
[TestScene(Name = "Anchor & Origin", Group = "Scene")]
public sealed partial class AnchorAndOriginTestScene : TestScene
{
    private static readonly (Anchor Anchor, string Label, uint Rgba)[] nine_anchors =
    [
        (Anchor.TopLeft, "TL", 0xF85149FF),
        (Anchor.TopCentre, "TC", 0xF0883EFF),
        (Anchor.TopRight, "TR", 0xD29922FF),
        (Anchor.CentreLeft, "CL", 0x3FB950FF),
        (Anchor.Centre, "C", 0x38BDF8FF),
        (Anchor.CentreRight, "CR", 0x58A6FFFF),
        (Anchor.BottomLeft, "BL", 0xA371F7FF),
        (Anchor.BottomCentre, "BC", 0xDB61A2FF),
        (Anchor.BottomRight, "BR", 0x7EE787FF),
    ];

    private Container? stage;
    private Box? stageBackdrop;
    private Box? relativeBar;
    private Box? relativePosMarker;
    private Box? marginChild;
    private Container?[] anchorTiles = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AnchorAndOriginTestScene"/> class.
    /// </summary>
    public AnchorAndOriginTestScene()
    {
        AddStep("Build 9-anchor stage with padding, margin, and relative axes", () =>
        {
            Clear();

            stage = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(460f, 300f),
                Padding = new MarginPadding(top: 12f, left: 16f, right: 24f, bottom: 20f),
            };

            stageBackdrop = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.FromRgba(0x1F6FEBFF),
                Alpha = 0.2f,
                Depth = 10f,
            };

            stage.Add(stageBackdrop);

            anchorTiles = new Container[nine_anchors.Length];

            for (var i = 0; i < nine_anchors.Length; i++)
            {
                var (anchor, label, rgba) = nine_anchors[i];
                var tile = new Container
                {
                    Anchor = anchor,
                    Origin = anchor,
                    Size = new Vector2(42f, 28f),
                    Depth = 1f,
                    Children =
                    [
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Size = Vector2.One,
                            Color = Color4.FromRgba(rgba),
                        },
                        new SpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Text = label,
                            Font = new FontUsage(size: 12f, weight: "Bold"),
                            Color = Color4.FromRgba(0x0D1117FF),
                        },
                    ],
                };

                anchorTiles[i] = tile;
                stage.Add(tile);
            }

            // Relative-width bar spanning 50% of padded stage width.
            relativeBar = new Box
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = 44f,
                RelativeSizeAxes = Axes.X,
                Width = 0.5f,
                Height = 14f,
                Color = Color4.FromRgba(0x58A6FFCC),
                Depth = 2f,
            };

            // Relative-positioned marker placed at (0.25, 0.75) of padded content space.
            relativePosMarker = new Box
            {
                RelativePositionAxes = Axes.Both,
                Position = new Vector2(0.25f, 0.75f),
                Origin = Anchor.Centre,
                Size = new Vector2(18f, 18f),
                Color = Color4.FromRgba(0xFFD700FF),
                Depth = 0f,
            };

            // Child with asymmetric Margin anchored at TopLeft.
            marginChild = new Box
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Margin = new MarginPadding(top: 50f, left: 60f, right: 0f, bottom: 0f),
                Size = new Vector2(36f, 22f),
                Color = Color4.FromRgba(0xF778BAFF),
                Depth = 0f,
            };

            stage.AddRange([relativeBar, relativePosMarker, marginChild]);
            Add(stage);
        });

        AddToggleStep("Highlight padded content backdrop", enabled =>
        {
            stageBackdrop?.Alpha = enabled ? 0.55f : 0.2f;
        });

        AddSliderStep("Stage width", 280, 620, 460, width =>
        {
            stage?.Width = width;
        });

        AddSliderStep("Uniform padding", 0, 40, 16, padding =>
        {
            stage?.Padding = MarginPadding.All(padding);
        });

        AddAssert("All 9 anchor tiles align with padded content bounds", () =>
        {
            TestAssert.NotNull(stage);
            TestAssert.Equal(9, anchorTiles.Length);

            var stageQuad = stage.ScreenSpaceDrawQuad;
            var padding = stage.Padding;
            var contentLeft = stageQuad.TopLeft.X + padding.Left;
            var contentTop = stageQuad.TopLeft.Y + padding.Top;
            var contentRight = stageQuad.BottomRight.X - padding.Right;
            var contentBottom = stageQuad.BottomRight.Y - padding.Bottom;
            var contentCentreX = (contentLeft + contentRight) * 0.5f;
            var contentCentreY = (contentTop + contentBottom) * 0.5f;

            var topLeftQuad = anchorTiles[0]!.ScreenSpaceDrawQuad;
            var centreQuad = anchorTiles[4]!.ScreenSpaceDrawQuad;
            var bottomRightQuad = anchorTiles[8]!.ScreenSpaceDrawQuad;

            TestAssert.True(MathF.Abs(topLeftQuad.TopLeft.X - contentLeft) < 0.5f);
            TestAssert.True(MathF.Abs(topLeftQuad.TopLeft.Y - contentTop) < 0.5f);
            TestAssert.True(MathF.Abs(centreQuad.Center.X - contentCentreX) < 0.5f);
            TestAssert.True(MathF.Abs(centreQuad.Center.Y - contentCentreY) < 0.5f);
            TestAssert.True(MathF.Abs(bottomRightQuad.BottomRight.X - contentRight) < 0.5f);
            TestAssert.True(MathF.Abs(bottomRightQuad.BottomRight.Y - contentBottom) < 0.5f);
        });

        AddAssert("Relative size, relative position, and margin compute expected screen geometry", () =>
        {
            TestAssert.NotNull(stage);
            TestAssert.NotNull(relativeBar);
            TestAssert.NotNull(relativePosMarker);
            TestAssert.NotNull(marginChild);

            var contentWidth = stage.DrawSize.X - stage.Padding.TotalHorizontal;
            var contentHeight = stage.DrawSize.Y - stage.Padding.TotalVertical;

            TestAssert.True(MathF.Abs(relativeBar.DrawSize.X - (contentWidth * 0.5f)) < 0.5f);

            var expectedMarkerX = stage.ScreenSpaceDrawQuad.TopLeft.X + stage.Padding.Left + (contentWidth * 0.25f);
            var expectedMarkerY = stage.ScreenSpaceDrawQuad.TopLeft.Y + stage.Padding.Top + (contentHeight * 0.75f);
            TestAssert.True(MathF.Abs(relativePosMarker.ScreenSpaceDrawQuad.Center.X - expectedMarkerX) < 0.5f);
            TestAssert.True(MathF.Abs(relativePosMarker.ScreenSpaceDrawQuad.Center.Y - expectedMarkerY) < 0.5f);

            var expectedMarginLeft = stage.ScreenSpaceDrawQuad.TopLeft.X + stage.Padding.Left + 60f;
            var expectedMarginTop = stage.ScreenSpaceDrawQuad.TopLeft.Y + stage.Padding.Top + 50f;
            TestAssert.True(MathF.Abs(marginChild.ScreenSpaceDrawQuad.TopLeft.X - expectedMarginLeft) < 0.5f);
            TestAssert.True(MathF.Abs(marginChild.ScreenSpaceDrawQuad.TopLeft.Y - expectedMarginTop) < 0.5f);
        });

        AddStep("Dynamically resize stage and re-verify relative scaling", () =>
        {
            TestAssert.NotNull(stage);
            stage.Width = 560f;
        });

        AddAssert("Relative bar expanded after stage resize", () =>
        {
            TestAssert.NotNull(stage);
            TestAssert.NotNull(relativeBar);

            var expectedWidth = (560f - stage.Padding.TotalHorizontal) * 0.5f;
            TestAssert.True(MathF.Abs(relativeBar.DrawSize.X - expectedWidth) < 0.5f);
        });
    }
}
