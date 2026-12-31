using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="FillFlowContainer"/> across <see cref="FillDirection.Horizontal"/>,
/// <see cref="FillDirection.Vertical"/>, and <see cref="FillDirection.Full"/> (row wrapping),
/// <see cref="FillFlowContainer{T}.Spacing"/>, <see cref="CompositeDrawable.AutoSizeAxes"/>,
/// dynamic add/remove, and <see cref="Drawable.Depth"/> reordering.
/// </summary>
[TestScene(Name = "FillFlowContainer", Group = "UI")]
public sealed partial class FillFlowContainerTestScene : TestScene
{
    private FillFlowContainer? horizontalFlow;
    private FillFlowContainer? verticalFlow;
    private FillFlowContainer? wrappingFlow;
    private Container? reorderedTile;

    /// <summary>
    /// Initializes a new instance of the <see cref="FillFlowContainerTestScene"/> class.
    /// </summary>
    public FillFlowContainerTestScene()
    {
        AddStep("Build Horizontal, Vertical, and Full wrapping FillFlowContainers", () =>
        {
            Clear();

            // 1. Horizontal single-row flow with AutoSizeAxes.Both.
            horizontalFlow = new FillFlowContainer
            {
                Position = new Vector2(20f, 36f),
                Direction = FillDirection.Horizontal,
                AutoSizeAxes = Axes.Both,
                Spacing = new Vector2(8f, 0f),
            };

            for (var i = 0; i < 4; i++)
                horizontalFlow.Add(createTile($"H{i + 1}", 64f, 36f, Color4.FromRgba(0x1F6FEBFF)));

            // 2. Vertical single-column flow with AutoSizeAxes.Both.
            verticalFlow = new FillFlowContainer
            {
                Position = new Vector2(20f, 112f),
                Direction = FillDirection.Vertical,
                AutoSizeAxes = Axes.Both,
                Spacing = new Vector2(0f, 6f),
            };

            for (var i = 0; i < 3; i++)
                verticalFlow.Add(createTile($"V{i + 1}", 110f, 32f, Color4.FromRgba(0x238636FF)));

            // 3. FillDirection.Full wrapping flow inside fixed width with AutoSizeAxes.Y.
            wrappingFlow = new FillFlowContainer
            {
                Position = new Vector2(180f, 112f),
                Direction = FillDirection.Full,
                Width = 300f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(8f, 8f),
                Masking = true,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
                Padding = MarginPadding.All(8f),
            };

            float[] widths = [84f, 96f, 76f, 110f, 88f, 64f];
            uint[] palette = [0xA371F7FF, 0x38BDF8FF, 0xF0883EFF, 0xDB61A2FF, 0x3FB950FF, 0xD29922FF];

            for (var i = 0; i < widths.Length; i++)
            {
                var tile = createTile($"W{i + 1}", widths[i], 34f, Color4.FromRgba(palette[i]));
                tile.Depth = i;

                if (i == widths.Length - 1)
                    reorderedTile = tile;

                wrappingFlow.Add(tile);
            }

            AddRange([
                createCaption("Horizontal (AutoSize Both)", 20f, 14f),
                horizontalFlow,
                createCaption("Vertical", 20f, 90f),
                verticalFlow,
                createCaption("Full (Row Wrapping, Width = 300)", 180f, 90f),
                wrappingFlow,
            ]);
        });

        AddSliderStep("Wrapping container width", 160f, 420f, 300f, width =>
        {
            wrappingFlow?.Width = width;
        });

        AddSliderStep("Horizontal spacing", 0f, 24f, 8f, spacing =>
        {
            horizontalFlow?.Spacing = new Vector2(spacing, 0f);
        });

        AddAssert("Horizontal, Vertical, and Full wrapping layouts positioned children cleanly", () =>
        {
            TestAssert.NotNull(horizontalFlow);
            TestAssert.NotNull(verticalFlow);
            TestAssert.NotNull(wrappingFlow);

            // 4 tiles * 64 + 3 gaps * 8 = 280 width.
            TestAssert.True(MathF.Abs(horizontalFlow.DrawSize.X - 280f) < 0.5f);
            TestAssert.True(MathF.Abs(horizontalFlow.DrawSize.Y - 36f) < 0.5f);

            // 3 tiles * 32 + 2 gaps * 6 = 108 height.
            TestAssert.True(MathF.Abs(verticalFlow.DrawSize.X - 110f) < 0.5f);
            TestAssert.True(MathF.Abs(verticalFlow.DrawSize.Y - 108f) < 0.5f);

            // Wrapping container (300px wide, 16px horizontal padding => 284px inner) must wrap onto at least 2 rows.
            TestAssert.True(wrappingFlow.DrawSize.Y > 80f);
            TestAssert.True(wrappingFlow.Children[0].Position.Y < wrappingFlow.Children[^1].Position.Y);
        });

        AddStep("Add extra item to horizontal flow and reorder last wrapping item via Depth", () =>
        {
            TestAssert.NotNull(horizontalFlow);
            TestAssert.NotNull(wrappingFlow);
            TestAssert.NotNull(reorderedTile);

            horizontalFlow.Add(createTile("H5", 64f, 36f, Color4.FromRgba(0x58A6FFFF)));

            // Higher Depth sorts first in FillFlowContainer layout order.
            reorderedTile.Depth = 100f;
        });

        AddAssert("Dynamic child addition grew horizontal flow and depth change reordered wrapping flow", () =>
        {
            TestAssert.NotNull(horizontalFlow);
            TestAssert.NotNull(wrappingFlow);
            TestAssert.NotNull(reorderedTile);

            // 5 tiles * 64 + 4 gaps * 8 = 352 width.
            TestAssert.True(MathF.Abs(horizontalFlow.DrawSize.X - 352f) < 0.5f);
            TestAssert.True(ReferenceEquals(wrappingFlow.Children[0], reorderedTile));
            TestAssert.True(reorderedTile.Position.Y < 1f);
        });
    }

    private static SpriteText createCaption(string text, float x, float y)
        => new()
        {
            Position = new Vector2(x, y),
            Text = text,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x8B949EFF),
        };

    private static Container createTile(string label, float width, float height, Color4 color)
        => new()
        {
            Size = new Vector2(width, height),
            Masking = true,
            CornerRadius = 6f,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = color,
                },
                new SpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = label,
                    Font = new FontUsage(size: 12f, weight: "Bold"),
                    Color = Color4.WHITE,
                },
            ],
        };
}
