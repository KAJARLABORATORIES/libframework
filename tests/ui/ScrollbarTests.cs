using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class ScrollbarTests
{
    [Fact]
    public void ScrollbarHidesWhenNotScrollableOrDisabledAndSizesThumbProportionally()
    {
        using var host = new HeadlessGameHost();
        using var game = new VisibilityAndSizingGame();
        host.RunFrames(game, 6);

        Assert.True(game.Verified);
    }

    [Fact]
    public void DraggingThumbAndClickingTrackScrollVerticalAndHorizontalContainers()
    {
        using var host = new HeadlessGameHost();
        using var game = new ThumbDragAndTrackClickGame(host);
        host.RunFrames(game, 14);

        Assert.True(game.Verified);
    }

    [Fact]
    public void CustomScrollbarFactoryHooksWorkAndSteadyStateAllocatesZeroBytes()
    {
        using var host = new HeadlessGameHost();
        using var game = new CustomScrollbarAndAllocationGame();
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    [Fact]
    public void ScrollbarUsesRoundedBoxTrackAndThumbWithPillDefaultAndDynamicCornerRadius()
    {
        using var host = new HeadlessGameHost();
        using var game = new RoundedScrollbarStyleGame();
        host.RunFrames(game, 4);

        Assert.True(game.Verified);
    }

    private sealed class RoundedScrollbarStyleGame : Game
    {
        private readonly ScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private int frame;

        public bool Verified { get; private set; }

        protected override void Load()
        {
            scroll.Add(new Box { Size = new Vector2(200f, 300f) });
            Root.Add(scroll);
        }

        protected override void Update()
        {
            frame++;

            if (frame == 2)
            {
                var bar = Assert.IsType<Scrollbar>(scroll.Scrollbar);
                Assert.Equal(new CornerRadius(float.MaxValue), bar.CornerRadius);

                var track = Assert.IsType<RoundedBox>(bar.Track);
                var thumb = Assert.IsType<RoundedBox>(bar.Thumb);
                Assert.Equal(new CornerRadius(float.MaxValue), track.CornerRadius);
                Assert.Equal(new CornerRadius(float.MaxValue), thumb.CornerRadius);

                // Customizing CornerRadius (including square 0 or asymmetric) updates default track & thumb.
                bar.CornerRadius = CornerRadius.ZERO;
                Assert.Equal(CornerRadius.ZERO, track.CornerRadius);
                Assert.Equal(CornerRadius.ZERO, thumb.CornerRadius);

                var custom = new CornerRadius(4f, 2f, 4f, 2f);
                bar.CornerRadius = custom;
                Assert.Equal(custom, track.CornerRadius);
                Assert.Equal(custom, thumb.CornerRadius);
                Verified = true;
            }
        }
    }

    private sealed class VisibilityAndSizingGame : Game
    {
        private readonly ScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private readonly Box content = new()
        {
            Size = new Vector2(200f, 80f),
        };

        private int frame;

        public bool Verified { get; private set; }

        protected override void Load()
        {
            scroll.Add(content);
            Root.Add(scroll);
        }

        protected override void Update()
        {
            frame++;

            if (frame == 2)
            {
                // No overflow -> scrollbar hidden.
                Assert.NotNull(scroll.Scrollbar);
                Assert.Equal(0f, scroll.Scrollbar.Alpha);
                Assert.False(scroll.Scrollbar.IsPresent);

                // Expand content to 400 -> viewport 100 / 400 = 0.25 -> thumb height = 25 (with MinThumbLength = 24).
                content.Height = 400f;
            }
            else if (frame == 3)
            {
                Assert.Equal(1f, scroll.Scrollbar!.Alpha);
                Assert.True(scroll.Scrollbar.IsPresent);
                Assert.Equal(scroll.Scrollbar.DrawSize, scroll.Scrollbar.Track!.DrawSize);
                Assert.Equal(25f, scroll.Scrollbar.Thumb!.DrawSize.Y);
                Assert.Equal(0f, scroll.Scrollbar.Thumb.Position.Y);

                // Extremely tall content clamps thumb to MinThumbLength (24).
                content.Height = 10000f;
                scroll.ScrollToEnd(animated: false);
            }
            else if (frame == 4)
            {
                Assert.Equal(24f, scroll.Scrollbar!.Thumb!.DrawSize.Y);
                Assert.Equal(76f, scroll.Scrollbar.Thumb.Position.Y);

                // Hiding via ScrollbarVisible = false hides scrollbar despite overflow.
                scroll.ScrollbarVisible = false;
                Assert.Equal(0f, scroll.Scrollbar.Alpha);
                Verified = true;
            }
        }
    }

    private sealed class ThumbDragAndTrackClickGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly ScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private readonly Box content = new()
        {
            Size = new Vector2(200f, 200f),
        };

        private int frame;

        public ThumbDragAndTrackClickGame(HeadlessGameHost host)
        {
            this.host = host;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            scroll.Add(content);
            Root.Add(scroll);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    // Viewport 100, content 200 -> thumb height 50, track length 100, available track 50.
                    // Scrollbar is anchored TopRight at x = 190..200.
                    Assert.Equal(50f, scroll.Scrollbar!.Thumb!.DrawSize.Y);

                    // Hover over thumb at (195, 25).
                    host.InjectMouseMove(new Vector2(195f, 25f));
                    break;

                case 3:
                    Assert.True(scroll.Scrollbar!.IsHovered);
                    Assert.Equal(scroll.Scrollbar.ThumbHoverColor, scroll.Scrollbar.Thumb!.Color);

                    // Press thumb at (195, 25), then drag down by 25px (even outside x=190..200) -> 50% scroll = 50px.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(195f, 25f));
                    host.InjectMouseMove(new Vector2(150f, 50f));
                    break;

                case 4:
                    Assert.True(scroll.Scrollbar!.IsThumbDragging);
                    Assert.Equal(scroll.Scrollbar.ThumbDragColor, scroll.Scrollbar.Thumb!.Color);
                    Assert.Equal(50f, scroll.Current);
                    Assert.Equal(50f, scroll.Target);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(150f, 50f));
                    break;

                case 5:
                    Assert.False(scroll.Scrollbar!.IsThumbDragging);

                    // Click track near start (195, 5) while thumb is at 25..75 -> jumps target to 0.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(195f, 5f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(195f, 5f));
                    break;

                case 6:
                    Assert.Equal(0f, scroll.Target);

                    // Switch to Horizontal: viewport 200, content 400 -> thumb width 100, available track 100.
                    // Horizontal scrollbar is anchored BottomLeft at y = 90..100.
                    scroll.Direction = Direction.Horizontal;
                    content.Size = new Vector2(400f, 100f);
                    break;

                case 7:
                    Assert.Equal(100f, scroll.Scrollbar!.Thumb!.DrawSize.X);

                    // Drag horizontal thumb from (50, 95) to (100, 95) -> +50px on 100px available = 50% of 200 = 100px.
                    host.InjectMouseMove(new Vector2(50f, 95f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(50f, 95f));
                    host.InjectMouseMove(new Vector2(100f, 95f));
                    break;

                case 8:
                    Assert.True(scroll.Scrollbar!.IsThumbDragging);
                    Assert.Equal(100f, scroll.Current);
                    Assert.Equal(100f, scroll.Target);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(100f, 95f));
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class CustomScrollbar : Scrollbar
    {
        public bool CustomStateCalled { get; private set; }

        public CustomScrollbar(Direction direction)
            : base(direction)
        {
            Thickness = 14f;
            TrackColor = Color4.BLACK;
            ThumbColor = Color4.CYAN;
        }

        protected override Drawable CreateTrack()
            => new Box { RelativeSizeAxes = Axes.Both, Alpha = 0.5f };

        protected override Drawable CreateThumb()
            => new Box { Alpha = 0.9f };

        protected override void UpdateVisualState()
        {
            CustomStateCalled = true;
            base.UpdateVisualState();
        }
    }

    private sealed class CustomScrollContainer : ScrollContainer
    {
        public CustomScrollbar? CreatedScrollbar { get; private set; }

        protected override Scrollbar CreateScrollbar()
        {
            CreatedScrollbar = new CustomScrollbar(Direction);
            return CreatedScrollbar;
        }
    }

    private sealed class CustomScrollbarAndAllocationGame : Game
    {
        private readonly CustomScrollContainer scroll = new()
        {
            Size = new Vector2(200f, 100f),
        };

        private int frameCount;

        public bool Verified { get; private set; }

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            scroll.Add(new Box { Size = new Vector2(200f, 400f) });
            Root.Add(scroll);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 2)
            {
                Assert.NotNull(scroll.CreatedScrollbar);
                Assert.Same(scroll.CreatedScrollbar, scroll.Scrollbar);
                Assert.True(scroll.CreatedScrollbar.CustomStateCalled);
                Assert.Equal(14f, scroll.CreatedScrollbar.DrawSize.X);
                Assert.Equal(0.5f, scroll.CreatedScrollbar.Track!.Alpha);
                Assert.Equal(0.9f, scroll.CreatedScrollbar.Thumb!.Alpha);
                Assert.Equal(Color4.CYAN, scroll.CreatedScrollbar.Thumb.Color);
                Verified = true;
            }
            else if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                scroll.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
