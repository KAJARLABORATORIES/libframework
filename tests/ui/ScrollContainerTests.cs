using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class ScrollContainerTests
{
    [Fact]
    public void VerticalAndHorizontalGeometryAndDirectionSwitchWorkCorrectly()
    {
        var scroll = new ScrollContainer
        {
            Size = new Vector2(200f, 100f),
        };

        Assert.True(scroll.Masking);
        Assert.Equal(Direction.Vertical, scroll.Direction);

        var item1 = new Box { Size = new Vector2(180f, 150f) };
        var item2 = new Box { Position = new Vector2(0f, 150f), Size = new Vector2(180f, 150f) };
        scroll.AddRange([item1, item2]);

        Assert.Equal(100f, scroll.DisplayableContent);
        Assert.Equal(300f, scroll.AvailableContent);
        Assert.Equal(200f, scroll.ScrollableExtent);
        Assert.True(scroll.IsScrolledToStart());
        Assert.False(scroll.IsScrolledToEnd());

        scroll.ScrollToEnd(animated: false);
        Assert.Equal(200f, scroll.Current);
        Assert.Equal(200f, scroll.Target);
        Assert.False(scroll.IsScrolledToStart());
        Assert.True(scroll.IsScrolledToEnd());

        // Switching to Horizontal resets scroll offset and switches auto-sized axis to X.
        item1.Position = Vector2.Zero;
        item1.Size = new Vector2(250f, 80f);
        item2.Position = new Vector2(250f, 0f);
        item2.Size = new Vector2(250f, 80f);

        scroll.Direction = Direction.Horizontal;
        Assert.Equal(0f, scroll.Current);
        Assert.Equal(0f, scroll.Target);
        Assert.Equal(200f, scroll.DisplayableContent);
        Assert.Equal(500f, scroll.AvailableContent);
        Assert.Equal(300f, scroll.ScrollableExtent);

        scroll.ScrollTo(120f, animated: false);
        Assert.Equal(120f, scroll.Current);

        // Content redirection preserves internal ScrollContent when user Children are cleared.
        Assert.Equal(2, scroll.Children.Count);
        scroll.Clear();
        Assert.Empty(scroll.Children);
        Assert.Equal(0f, scroll.AvailableContent);
    }

    [Fact]
    public void ExponentialDampingIsFrameRateIndependentAndSnapsToTarget()
    {
        var clockA = new ManualClock();
        var clockB = new ManualClock();

        var scrollA = createTestScroll(clockA);
        var scrollB = createTestScroll(clockB);

        scrollA.ScrollTo(200f, animated: true);
        scrollB.ScrollTo(200f, animated: true);

        // Advance 100ms in 10 x 10ms steps vs 4 x 25ms steps.
        for (var i = 0; i < 10; i++)
        {
            clockA.Advance(10.0);
            scrollA.UpdateSubTree();
        }

        for (var i = 0; i < 4; i++)
        {
            clockB.Advance(25.0);
            scrollB.UpdateSubTree();
        }

        Assert.InRange(MathF.Abs(scrollA.Current - scrollB.Current), 0f, 1e-3f);
        Assert.True(scrollA.Current > 100f && scrollA.Current < 200f);

        // Advance long enough to snap cleanly to Target.
        for (var i = 0; i < 120; i++)
        {
            clockA.Advance(16.0);
            scrollA.UpdateSubTree();
        }

        Assert.Equal(200f, scrollA.Current);
        Assert.Equal(200f, scrollA.Target);

        static ScrollContainer createTestScroll(ManualClock clock)
        {
            var container = new ScrollContainer
            {
                Size = new Vector2(100f, 100f),
                Clock = clock,
            };
            container.Add(new Box { Size = new Vector2(100f, 400f) });
            container.UpdateSubTree();
            return container;
        }
    }

    [Fact]
    public void WheelDragKeyboardAndElasticClampExtensionWorkDeterministically()
    {
        using var host = new HeadlessGameHost();
        using var game = new InteractionTestGame(host);
        host.RunFrames(game, 18);

        Assert.True(game.Verified);
    }

    [Fact]
    public void ScrollIntoViewAndMaskingProtectOffscreenItemsAndHandleNestedFlow()
    {
        using var host = new HeadlessGameHost();
        using var game = new MaskingAndScrollIntoViewGame(host);
        host.RunFrames(game, 10);

        Assert.True(game.Verified);
    }

    [Fact]
    public void SteadyStateScrollContainerUpdateAllocatesZeroBytes()
    {
        using var host = new HeadlessGameHost();
        using var game = new SteadyStateGame();
        host.RunFrames(game, 25);

        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    [Fact]
    public void InvalidConfigurationThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScrollContainer((Direction)99));

        var scroll = new ScrollContainer();
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.Direction = (Direction)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.ScrollDistance = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.ScrollDistance = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.ClampExtension = -5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.DistanceDecayScroll = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.DistanceDecayJump = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.DistanceDecayClamp = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.ScrollTo(float.NaN));

        var stray = new Box();
        Assert.Throws<ArgumentException>(() => scroll.GetChildPosInContent(stray));
    }

    private sealed class ManualClock : IFrameBasedClock
    {
        public double CurrentTime { get; private set; }

        public double ElapsedFrameTime { get; private set; }

        public double Rate => 1.0;

        public bool IsRunning => true;

        public void Advance(double elapsedMilliseconds)
        {
            ElapsedFrameTime = elapsedMilliseconds;
            CurrentTime += elapsedMilliseconds;
        }

        public void ProcessFrame()
        {
        }
    }

    private sealed class InteractionTestGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly ManualClock deterministicClock = new();
        private readonly ScrollContainer scroll = new()
        {
            Position = new Vector2(10f, 10f),
            Size = new Vector2(200f, 100f),
            ScrollDistance = 50f,
            ProcessCustomClock = false,
        };

        private int frame;

        public InteractionTestGame(HeadlessGameHost host)
        {
            this.host = host;
            scroll.Clock = deterministicClock;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            scroll.Add(new Box { Size = new Vector2(200f, 300f) });
            Root.Add(scroll);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            deterministicClock.Advance(50.0);
            frame++;

            switch (frame)
            {
                case 1:
                    // Mouse wheel down (SDL negative Y) increases Target by ScrollDistance (50).
                    host.InjectMouseScroll(new Vector2(0f, -1f), new Vector2(50f, 50f));
                    break;

                case 2:
                    Assert.Equal(50f, scroll.Target);
                    break;

                case 3:
                    Assert.True(scroll.Current > 0f && scroll.Current <= 50f);

                    // Strict clamp at 0 when scrolling up past start with ClampExtension = 0.
                    host.InjectMouseScroll(new Vector2(0f, 5f), new Vector2(50f, 50f));
                    break;

                case 4:
                    Assert.Equal(0f, scroll.Target);

                    // Drag content up by 80px -> scrolls down to 80.
                    host.InjectMouseMove(new Vector2(60f, 90f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(60f, 90f));
                    host.InjectMouseMove(new Vector2(60f, 10f));
                    break;

                case 5:
                    Assert.Equal(80f, scroll.Current);
                    Assert.Equal(80f, scroll.Target);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(60f, 10f));
                    break;

                case 6:
                    // Disable DragToScroll -> dragging must not move scroll.
                    scroll.DragToScroll = false;
                    host.InjectMouseDown(MouseButton.Left, new Vector2(60f, 80f));
                    host.InjectMouseMove(new Vector2(60f, 20f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(60f, 20f));
                    break;

                case 7:
                    Assert.Equal(80f, scroll.Current);

                    // Enable ClampExtension and drag past ScrollableExtent (200) into elastic overscroll.
                    scroll.DragToScroll = true;
                    scroll.ClampExtension = 40f;
                    scroll.ScrollToEnd(animated: false);
                    host.InjectMouseDown(MouseButton.Left, new Vector2(60f, 80f));
                    host.InjectMouseMove(new Vector2(60f, 20f)); // +60 -> clamped at 200 + 40 = 240
                    break;

                case 8:
                    Assert.Equal(240f, scroll.Current);
                    Assert.Equal(240f, scroll.Target);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(60f, 20f));
                    break;

                case 9:
                    // Elastic return pulls Target/Current back toward 200 (after frame 9 UpdateChildren runs).
                    Assert.True(scroll.Target <= 240f);
                    break;

                case 10:
                    Assert.True(scroll.Target < 240f);
                    scroll.ClampExtension = 0f;
                    scroll.ScrollToStart(animated: false);

                    // Click scroll container to focus, then test keyboard navigation.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(50f, 50f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(50f, 50f));
                    break;

                case 11:
                    Assert.True(scroll.HasFocus);
                    host.InjectKeyDown(Key.PageDown);
                    host.InjectKeyUp(Key.PageDown);
                    break;

                case 12:
                    Assert.Equal(100f, scroll.Target);
                    host.InjectKeyDown(Key.Down);
                    host.InjectKeyUp(Key.Down);
                    break;

                case 13:
                    Assert.Equal(150f, scroll.Target);
                    host.InjectKeyDown(Key.End);
                    host.InjectKeyUp(Key.End);
                    break;

                case 14:
                    Assert.Equal(200f, scroll.Target);

                    // Ctrl+Home must be ignored by ScrollContainer.
                    host.InjectKeyDown(Key.ControlLeft, KeyModifiers.Control);
                    host.InjectKeyDown(Key.Home, KeyModifiers.Control);
                    host.InjectKeyUp(Key.Home, KeyModifiers.Control);
                    host.InjectKeyUp(Key.ControlLeft, KeyModifiers.None);
                    break;

                case 15:
                    Assert.Equal(200f, scroll.Target);
                    host.InjectKeyDown(Key.Home);
                    host.InjectKeyUp(Key.Home);
                    break;

                case 16:
                    Assert.Equal(0f, scroll.Target);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class MaskingAndScrollIntoViewGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly ScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private readonly FillFlowContainer list = new()
        {
            Direction = FillDirection.Vertical,
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 10f),
        };

        private readonly List<Button> buttons = [];
        private int lastClickedIndex = -1;
        private int frame;

        public MaskingAndScrollIntoViewGame(HeadlessGameHost host)
        {
            this.host = host;

            for (var i = 0; i < 6; i++)
            {
                var index = i;
                var btn = new Button
                {
                    Size = new Vector2(160f, 40f),
                    Text = $"Item {i}",
                    Action = () => lastClickedIndex = index,
                };
                buttons.Add(btn);
                list.Add(btn);
            }
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            scroll.Add(list);
            Root.Add(scroll);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 1:
                    // Item 4 is at y = 4 * (40 + 10) = 200..240 (well outside 0..100 viewport).
                    Assert.Equal(200f, scroll.GetChildPosInContent(buttons[4]));

                    // Clicking outside the masked ScrollContainer bounds (y=220) must be rejected.
                    host.InjectMouseMove(new Vector2(40f, 220f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 220f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 220f));
                    break;

                case 2:
                    Assert.Equal(-1, lastClickedIndex);

                    // Item 0 (0..40) is already visible -> ScrollIntoView does nothing.
                    scroll.ScrollIntoView(buttons[0], animated: false);
                    Assert.Equal(0f, scroll.Target);

                    // ScrollIntoView on Item 4 (200..240) aligns bottom (240) with viewport bottom (100) -> Target = 140.
                    scroll.ScrollIntoView(buttons[4], animated: false);
                    Assert.Equal(140f, scroll.Current);
                    Assert.Equal(140f, scroll.Target);
                    break;

                case 3:
                    // Now Item 4 is at screen y = 200 - 140 = 60..100; clicking at y=80 must activate it!
                    host.InjectMouseMove(new Vector2(40f, 80f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 80f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 80f));
                    break;

                case 4:
                    Assert.Equal(4, lastClickedIndex);

                    // ScrollIntoView on Item 1 (50..90) above viewport (140..240) aligns top edge -> Target = 50.
                    scroll.ScrollIntoView(buttons[1], animated: false);
                    Assert.Equal(50f, scroll.Current);

                    // ScrollTo(Drawable) aligns top edge of Item 3 (150).
                    scroll.ScrollTo(buttons[3], animated: false);
                    Assert.Equal(150f, scroll.Current);

                    Verified = true;
                    break;
            }
        }
    }

    private sealed class SteadyStateGame : Game
    {
        private readonly ScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private int frameCount;

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            scroll.Add(new Box { Size = new Vector2(200f, 400f) });
            Root.Add(scroll);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                scroll.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
