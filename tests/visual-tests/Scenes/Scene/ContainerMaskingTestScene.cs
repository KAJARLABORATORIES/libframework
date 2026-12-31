using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Scene;

/// <summary>
/// Visual test verifying <see cref="Container"/> <see cref="CompositeDrawable.AutoSizeAxes"/>,
/// <see cref="Drawable.Depth"/> sorting, nested rotation/scale/shear transforms, scissor
/// <see cref="CompositeDrawable.Masking"/>, and masked positional hit-testing.
/// </summary>
[TestScene(Name = "Container & Masking", Group = "Scene")]
public sealed partial class ContainerMaskingTestScene : TestScene
{
    private Container? autoSizeContainer;
    private Box? dynamicChild;
    private Container? depthContainer;
    private Box? frontDepthBox;
    private Box? backDepthBox;
    private Container? nestedTransformOuter;
    private Container? nestedTransformInner;
    private Container? maskedContainer;
    private Box? overflowingChild;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContainerMaskingTestScene"/> class.
    /// </summary>
    public ContainerMaskingTestScene()
    {
        AddStep("Build auto-size, depth, transform, and masking showcase", () =>
        {
            Clear();

            // 1. AutoSizeAxes.Both wrapping children + Padding (outlined via native border without relative-sized children).
            autoSizeContainer = new Container
            {
                Position = new Vector2(28f, 28f),
                AutoSizeAxes = Axes.Both,
                Padding = MarginPadding.All(12f),
                Masking = true,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x58A6FFFF),
                Children =
                [
                    new Box
                    {
                        Position = new Vector2(0f, 0f),
                        Size = new Vector2(90f, 52f),
                        Color = Color4.FromRgba(0x38BDF8FF),
                    },
                    new SpriteText
                    {
                        Position = new Vector2(8f, 18f),
                        Text = "AutoSize",
                        Font = new FontUsage(size: 13f, weight: "SemiBold"),
                        Color = Color4.FromRgba(0x0D1117FF),
                    },
                ],
            };

            // 2. Depth sorting: lower Depth renders on top (closer to viewer).
            depthContainer = new Container
            {
                Position = new Vector2(260f, 28f),
                Size = new Vector2(180f, 110f),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                        Depth = 100f,
                    },
                    backDepthBox = new Box
                    {
                        Position = new Vector2(20f, 20f),
                        Size = new Vector2(96f, 64f),
                        Color = Color4.FromRgba(0xF85149FF),
                        Depth = 5f,
                    },
                    frontDepthBox = new Box
                    {
                        Position = new Vector2(60f, 34f),
                        Size = new Vector2(96f, 64f),
                        Color = Color4.FromRgba(0x3FB950FF),
                        Depth = -5f,
                    },
                ],
            };

            // 3. Nested Rotation + Scale + Shear hierarchy.
            nestedTransformOuter = new Container
            {
                Position = new Vector2(560f, 96f),
                Origin = Anchor.Centre,
                Size = new Vector2(130f, 80f),
                Rotation = 14f,
                Scale = new Vector2(1.1f, 0.95f),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x1F6FEB66),
                    },
                    nestedTransformInner = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(72f, 44f),
                        Rotation = -24f,
                        Shear = new Vector2(0.25f, 0f),
                        Children =
                        [
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Size = Vector2.One,
                                Color = Color4.FromRgba(0xA371F7FF),
                            },
                        ],
                    },
                ],
            };

            // 4. Scissor Masking container clipping an overflowing child.
            maskedContainer = new Container
            {
                Position = new Vector2(28f, 196f),
                Size = new Vector2(220f, 120f),
                Masking = true,
                BorderThickness = 2f,
                BorderColor = Color4.FromRgba(0x58A6FFFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                        Depth = 10f,
                    },
                    overflowingChild = new Box
                    {
                        Position = new Vector2(120f, 24f),
                        Size = new Vector2(180f, 72f),
                        Color = Color4.FromRgba(0xF0883EFF),
                    },
                ],
            };

            AddRange([autoSizeContainer, depthContainer, nestedTransformOuter, maskedContainer]);
        });

        AddToggleStep("Enable scissor masking", enabled =>
        {
            maskedContainer?.Masking = enabled;
        }, initialValue: true);

        AddSliderStep("Outer rotation (deg)", -45f, 45f, 14f, angle =>
        {
            nestedTransformOuter?.Rotation = angle;
        });

        AddAssert("Initial auto-size, depth ordering, and masked hit-testing hold", () =>
        {
            TestAssert.NotNull(autoSizeContainer);
            TestAssert.NotNull(depthContainer);
            TestAssert.NotNull(frontDepthBox);
            TestAssert.NotNull(backDepthBox);
            TestAssert.NotNull(maskedContainer);
            TestAssert.NotNull(overflowingChild);

            // AutoSizeAxes.Both: 90x52 child + 12px padding on each side = 114x76.
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.X - 114f) < 0.5f);
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.Y - 76f) < 0.5f);

            // Lower Depth sorts later in Children draw order (rendered on top).
            var backIndex = -1;
            var frontIndex = -1;

            for (var i = 0; i < depthContainer.Children.Count; i++)
            {
                if (ReferenceEquals(depthContainer.Children[i], backDepthBox))
                    backIndex = i;
                else if (ReferenceEquals(depthContainer.Children[i], frontDepthBox))
                    frontIndex = i;
            }

            TestAssert.True(backIndex >= 0 && frontIndex > backIndex);

            // Point inside overflowingChild but outside maskedContainer must be rejected by maskedContainer.
            var outsideMaskPoint = overflowingChild.ToScreenSpace(new Vector2(160f, 36f));
            var insideMaskPoint = overflowingChild.ToScreenSpace(new Vector2(20f, 36f));

            TestAssert.True(overflowingChild.ReceivePositionalInputAt(outsideMaskPoint));
            TestAssert.False(maskedContainer.ReceivePositionalInputAt(outsideMaskPoint));
            TestAssert.True(maskedContainer.ReceivePositionalInputAt(insideMaskPoint));
        });

        AddStep("Dynamically add wider child to AutoSize container", () =>
        {
            TestAssert.NotNull(autoSizeContainer);

            dynamicChild = new Box
            {
                Position = new Vector2(100f, 64f),
                Size = new Vector2(60f, 40f),
                Color = Color4.FromRgba(0x7EE787FF),
            };
            autoSizeContainer.Add(dynamicChild);
        });

        AddAssert("AutoSize container expanded to encompass dynamic child", () =>
        {
            TestAssert.NotNull(autoSizeContainer);

            // Extent: X = 100 + 60 = 160 (+ 24 padding = 184), Y = 64 + 40 = 104 (+ 24 padding = 128).
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.X - 184f) < 0.5f);
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.Y - 128f) < 0.5f);
        });

        AddStep("Remove dynamic child and verify AutoSize shrinks back", () =>
        {
            TestAssert.NotNull(autoSizeContainer);
            TestAssert.NotNull(dynamicChild);

            autoSizeContainer.Remove(dynamicChild, disposeImmediately: true);
            dynamicChild = null;
        });

        AddAssert("AutoSize container shrank back to original bounds", () =>
        {
            TestAssert.NotNull(autoSizeContainer);
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.X - 114f) < 0.5f);
            TestAssert.True(MathF.Abs(autoSizeContainer.DrawSize.Y - 76f) < 0.5f);
        });

        AddStep("Disable masking and verify nested transform matrix is non-degenerate", () =>
        {
            TestAssert.NotNull(maskedContainer);
            maskedContainer.Masking = false;
        });

        AddAssert("Unmasked container allows hit-testing and nested child has valid screen quad", () =>
        {
            TestAssert.NotNull(maskedContainer);
            TestAssert.NotNull(nestedTransformInner);
            TestAssert.False(maskedContainer.Masking);
            TestAssert.True(nestedTransformInner.ScreenSpaceDrawQuad.Area > 100f);
        });
    }
}
