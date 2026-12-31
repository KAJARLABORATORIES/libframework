using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="ScrollContainer"/> in <see cref="Direction.Vertical"/> and
/// <see cref="Direction.Horizontal"/> modes, mouse-wheel scrolling, programmatic
/// <see cref="ScrollContainer{T}.ScrollTo(float, bool)"/> / <see cref="ScrollContainer{T}.ScrollToStart"/> /
/// <see cref="ScrollContainer{T}.ScrollToEnd"/>, <see cref="ScrollContainer{T}.ClampExtension"/>,
/// <see cref="ScrollContainer{T}.ScrollbarVisible"/>, and non-overflowing (<see cref="ScrollContainer{T}.ScrollableExtent"/> == 0) edge cases.
/// </summary>
[TestScene(Name = "ScrollContainer", Group = "UI")]
public sealed partial class ScrollContainerTestScene : ManualInputTestScene
{
    private ScrollContainer? verticalScroll;
    private ScrollContainer? horizontalScroll;
    private ScrollContainer? fittingScroll;
    private FillFlowContainer? verticalList;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScrollContainerTestScene"/> class.
    /// </summary>
    public ScrollContainerTestScene()
    {
        AddStep("Build Vertical, Horizontal, and Fitting ScrollContainers", () =>
        {
            Clear();

            // 1. Vertical overflowing ScrollContainer with ClampExtension.
            verticalScroll = new ScrollContainer(Direction.Vertical)
            {
                Position = new Vector2(20f, 36f),
                Size = new Vector2(260f, 160f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
                ClampExtension = 24f,
            };

            verticalList = new FillFlowContainer
            {
                Direction = FillDirection.Vertical,
                RelativeSizeAxes = Axes.X,
                Width = 1f,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding(6f, 6f, 16f, 6f),
                Spacing = new Vector2(0f, 6f),
            };

            for (var i = 0; i < 10; i++)
                verticalList.Add(createRow(i + 1));

            verticalScroll.Add(verticalList);

            // 2. Non-overflowing ScrollContainer edge case (content fits completely inside viewport).
            fittingScroll = new ScrollContainer(Direction.Vertical)
            {
                Position = new Vector2(304f, 36f),
                Size = new Vector2(260f, 160f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            var smallList = new FillFlowContainer
            {
                Direction = FillDirection.Vertical,
                RelativeSizeAxes = Axes.X,
                Width = 1f,
                AutoSizeAxes = Axes.Y,
                Padding = MarginPadding.All(6f),
                Spacing = new Vector2(0f, 6f),
            };

            smallList.Add(createRow(1));
            smallList.Add(createRow(2));
            fittingScroll.Add(smallList);

            // 3. Horizontal overflowing ScrollContainer.
            horizontalScroll = new ScrollContainer(Direction.Horizontal)
            {
                Position = new Vector2(20f, 226f),
                Size = new Vector2(544f, 92f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            var horizontalList = new FillFlowContainer
            {
                Direction = FillDirection.Horizontal,
                AutoSizeAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Height = 1f,
                Padding = new MarginPadding(6f, 6f, 6f, 16f),
                Spacing = new Vector2(8f, 0f),
            };

            for (var i = 0; i < 10; i++)
            {
                horizontalList.Add(new Container
                {
                    Size = new Vector2(96f, 64f),
                    Masking = true,
                    CornerRadius = 6f,
                    Children =
                    [
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Size = Vector2.One,
                            Color = i % 2 == 0 ? Color4.FromRgba(0x1F6FEBFF) : Color4.FromRgba(0x238636FF),
                        },
                        new SpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Text = string.Create(CultureInfo.InvariantCulture, $"Card {i + 1}"),
                            Font = new FontUsage(size: 13f, weight: "SemiBold"),
                            Color = Color4.WHITE,
                        },
                    ],
                });
            }

            horizontalScroll.Add(horizontalList);

            AddRange([
                createCaption("Vertical Overflow (10 rows)", 20f, 14f),
                verticalScroll,
                createCaption("Fits Viewport (ScrollableExtent = 0)", 304f, 14f),
                fittingScroll,
                createCaption("Horizontal Overflow (10 cards)", 20f, 204f),
                horizontalScroll,
            ]);
        });

        AddToggleStep("Show vertical scrollbar", visible =>
        {
            verticalScroll?.ScrollbarVisible = visible;
        }, initialValue: true);

        AddAssert("Overflowing containers report positive ScrollableExtent while fitting container reports 0", () =>
        {
            TestAssert.NotNull(verticalScroll);
            TestAssert.NotNull(horizontalScroll);
            TestAssert.NotNull(fittingScroll);

            TestAssert.True(verticalScroll.ScrollableExtent > 100f);
            TestAssert.True(horizontalScroll.ScrollableExtent > 200f);
            TestAssert.Equal(0f, fittingScroll.ScrollableExtent);
        });

        AddStep("Scroll vertical container via mouse wheel and horizontal container via ScrollToEnd", () =>
        {
            TestAssert.NotNull(verticalScroll);
            TestAssert.NotNull(horizontalScroll);

            MoveMouseTo(verticalScroll);
            Scroll(new Vector2(0f, -2f));

            horizontalScroll.ScrollToEnd(animated: false);
        });

        AddWaitTimeStep("Allow damped vertical wheel scroll to advance (120 ms)", 120.0);

        AddAssert("Vertical wheel scrolled downward and horizontal jumped to end", () =>
        {
            TestAssert.NotNull(verticalScroll);
            TestAssert.NotNull(horizontalScroll);

            TestAssert.True(verticalScroll.Target > 0f);
            TestAssert.True(verticalScroll.Current > 0f);
            TestAssert.True(MathF.Abs(horizontalScroll.Current - horizontalScroll.ScrollableExtent) < 0.5f);
        });

        AddStep("Scroll vertical container to end, then back to start, and test fitting container wheel clamp", () =>
        {
            TestAssert.NotNull(verticalScroll);
            TestAssert.NotNull(fittingScroll);

            verticalScroll.ScrollToEnd(animated: false);
            TestAssert.True(MathF.Abs(verticalScroll.Current - verticalScroll.ScrollableExtent) < 0.5f);

            verticalScroll.ScrollTo(80f, animated: false);
            TestAssert.True(MathF.Abs(verticalScroll.Current - 80f) < 0.5f);

            verticalScroll.ScrollToStart(animated: false);

            MoveMouseTo(fittingScroll);
            Scroll(new Vector2(0f, -3f));
        });

        AddAssert("Programmatic ScrollToStart reset offset and fitting container stayed at 0", () =>
        {
            TestAssert.NotNull(verticalScroll);
            TestAssert.NotNull(fittingScroll);

            TestAssert.Equal(0f, verticalScroll.Current);
            TestAssert.Equal(0f, fittingScroll.Current);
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

    private static Container createRow(int number)
        => new()
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 34f),
            Masking = true,
            CornerRadius = 6f,
            Children =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Size = Vector2.One,
                    Color = number % 2 == 0 ? Color4.FromRgba(0x21262DFF) : Color4.FromRgba(0x30363DFF),
                },
                new SpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    X = 12f,
                    Text = string.Create(CultureInfo.InvariantCulture, $"Scrollable Row #{number}"),
                    Font = new FontUsage(size: 13f),
                    Color = Color4.FromRgba(0xE6EDF3FF),
                },
            ],
        };
}
