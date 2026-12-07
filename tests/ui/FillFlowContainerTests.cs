using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class FillFlowContainerTests
{
    [Fact]
    public void VerticalAndHorizontalFlowsPositionChildrenWithSpacingPaddingAndMargins()
    {
        var vertical = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Padding = new MarginPadding(10f, 12f, 14f, 16f),
            Spacing = new Vector2(5f, 8f),
        };

        var v1 = new Box { Size = new Vector2(40f, 20f) };
        var v2 = new Box { Size = new Vector2(60f, 30f), Margin = new MarginPadding(2f, 3f, 4f, 5f) };
        var v3 = new Box { Size = new Vector2(50f, 10f) };
        vertical.AddRange([v1, v2, v3]);

        // AutoSize triggers UpdateLayoutBeforeAutoSize() synchronously:
        // v1: y=0 (h=20)
        // v2: y=28 (layout h=30+3+5=38)
        // v3: y=74 (h=10)
        // total content width = max(40, 60+2+4=66, 50) = 66; height = 84
        Assert.Equal(new Vector2(66f + 24f, 84f + 28f), vertical.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), v1.Position);
        Assert.Equal(new Vector2(0f, 28f), v2.Position);
        Assert.Equal(new Vector2(0f, 74f), v3.Position);

        var horizontal = new FillFlowContainer<Box>
        {
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.Both,
            Padding = new MarginPadding(4f, 6f, 8f, 10f),
            Spacing = new Vector2(10f, 99f),
        };

        var h1 = new Box { Size = new Vector2(30f, 20f) };
        var h2 = new Box { Size = new Vector2(50f, 40f), Margin = new MarginPadding(3f, 0f, 5f, 0f) };
        horizontal.AddRange([h1, h2]);

        Assert.Equal(new Vector2(30f + 10f + 58f + 12f, 40f + 16f), horizontal.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), h1.Position);
        Assert.Equal(new Vector2(40f, 0f), h2.Position);
    }

    [Fact]
    public void FullFlowWrapsAcrossRowsRespectsMaxRowHeightAndSupportsAutoSizeY()
    {
        var flow = new FillFlowContainer
        {
            Direction = FillDirection.Full,
            Width = 220f,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding(10f),
            Spacing = new Vector2(10f, 12f),
        };

        // Available ChildSize.X = 200
        var c1 = new Box { Size = new Vector2(90f, 20f) };
        var c2 = new Box { Size = new Vector2(95f, 35f) }; // 90 + 10 + 95 = 195 <= 200 -> row 0 (height 35)
        var c3 = new Box { Size = new Vector2(60f, 15f) }; // 195 + 10 + 60 = 265 > 200 -> row 1 (y = 35 + 12 = 47)
        var c4 = new Box { Size = new Vector2(250f, 25f) }; // 60 + 10 + 250 > 200 -> row 2 (y = 47 + 15 + 12 = 74)
        var c5 = new Box { Size = new Vector2(30f, 10f) }; // 250 + 10 + 30 > 200 -> row 3 (y = 74 + 25 + 12 = 111)
        flow.AddRange([c1, c2, c3, c4, c5]);

        // Total height = 10 + 111 + 10 + 10 = 141
        Assert.Equal(new Vector2(220f, 141f), flow.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), c1.Position);
        Assert.Equal(new Vector2(100f, 0f), c2.Position);
        Assert.Equal(new Vector2(0f, 47f), c3.Position);
        Assert.Equal(new Vector2(0f, 74f), c4.Position);
        Assert.Equal(new Vector2(0f, 111f), c5.Position);
    }

    [Fact]
    public void FullFlowWithAutoSizeXDoesNotWrapAndSupportsRelativeChildrenOnVerticalFlow()
    {
        var unboundedFull = new FillFlowContainer
        {
            Direction = FillDirection.Full,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(5f, 5f),
        };

        var u1 = new Box { Size = new Vector2(100f, 20f) };
        var u2 = new Box { Size = new Vector2(150f, 30f) };
        unboundedFull.AddRange([u1, u2]);

        Assert.Equal(new Vector2(255f, 30f), unboundedFull.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), u1.Position);
        Assert.Equal(new Vector2(105f, 0f), u2.Position);

        var verticalRelative = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            Width = 300f,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding(10f, 5f, 10f, 5f),
            Spacing = new Vector2(0f, 6f),
        };

        var r1 = new Box { RelativeSizeAxes = Axes.X, Size = new Vector2(0.5f, 20f) };
        var r2 = new Box { RelativeSizeAxes = Axes.X, Size = new Vector2(1f, 30f) };
        verticalRelative.AddRange([r1, r2]);

        Assert.Equal(new Vector2(300f, 66f), verticalRelative.DrawSize);
        Assert.Equal(new Vector2(140f, 20f), r1.DrawSize);
        Assert.Equal(new Vector2(280f, 30f), r2.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), r1.Position);
        Assert.Equal(new Vector2(0f, 26f), r2.Position);
    }

    [Fact]
    public void HiddenChildrenDepthOrderAndDynamicMutationsTriggerRecomputationOnlyWhenInvalidated()
    {
        var flow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            AutoSizeAxes = Axes.Both,
            Spacing = new Vector2(0f, 4f),
        };

        var a = new Box { Size = new Vector2(40f, 20f), Depth = 1f };
        var hidden = new Box { Size = new Vector2(100f, 50f), Alpha = 0f, Depth = 0.5f };
        var b = new Box { Size = new Vector2(30f, 15f), Depth = 0f };
        flow.AddRange([a, hidden, b]);

        // Depth order: higher depth draws earlier (a:1, hidden:0.5, b:0)
        Assert.Equal(new Vector2(40f, 39f), flow.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), a.Position);
        Assert.Equal(new Vector2(0f, 24f), b.Position);

        var countAfterInitial = flow.LayoutRecomputeCount;

        // Reading DrawSize again must not recompute layout.
        _ = flow.DrawSize;
        Assert.Equal(countAfterInitial, flow.LayoutRecomputeCount);

        // Showing hidden child inserts it between a and b.
        hidden.Alpha = 1f;
        Assert.Equal(new Vector2(100f, 93f), flow.DrawSize);
        Assert.Equal(countAfterInitial + 1, flow.LayoutRecomputeCount);
        Assert.Equal(new Vector2(0f, 24f), hidden.Position);
        Assert.Equal(new Vector2(0f, 78f), b.Position);

        // Changing Depth reorders items; switching to Horizontal clears Y offsets.
        b.Depth = 2f; // order: b(2), a(1), hidden(0.5)
        flow.Direction = FillDirection.Horizontal;
        flow.Spacing = new Vector2(10f, 0f);

        Assert.Equal(new Vector2(30f + 10f + 40f + 10f + 100f, 50f), flow.DrawSize);
        Assert.Equal(new Vector2(0f, 0f), b.Position);
        Assert.Equal(new Vector2(40f, 0f), a.Position);
        Assert.Equal(new Vector2(90f, 0f), hidden.Position);
    }

    [Fact]
    public void InvalidDirectionOrSpacingThrows()
    {
        var flow = new FillFlowContainer();
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Direction = (FillDirection)999);
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Spacing = new Vector2(float.NaN, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Spacing = new Vector2(0f, float.PositiveInfinity));
    }

    [Fact]
    public void SteadyStateHeadlessUpdateDoesNotRecomputeLayoutOrAllocate()
    {
        using var game = new FlowSteadyStateGame();
        using var host = new HeadlessGameHost();
        host.RunFrames(game, 25);

        Assert.Equal(new Vector2(0f, 0f), game.First.Position);
        Assert.Equal(new Vector2(0f, 30f), game.Second.Position);
        Assert.Equal(game.CountAfterWarmup, game.Flow.LayoutRecomputeCount);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    private sealed class FlowSteadyStateGame : Game
    {
        private int frameCount;

        public FillFlowContainer Flow { get; } = new()
        {
            Direction = FillDirection.Vertical,
            Size = new Vector2(200f, 200f),
            Spacing = new Vector2(0f, 10f),
        };

        public Box First { get; } = new() { Size = new Vector2(80f, 20f) };

        public Box Second { get; } = new() { Size = new Vector2(80f, 20f) };

        public int CountAfterWarmup { get; private set; } = -1;

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            Flow.AddRange([First, Second]);
            Root.Add(Flow);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 5)
            {
                CountAfterWarmup = Flow.LayoutRecomputeCount;
            }
            else if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                Flow.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
