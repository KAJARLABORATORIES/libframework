using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class ClickableContainerTests
{
    [Fact]
    public void MouseClickHoverPressAndEnabledGatingWorkDeterministically()
    {
        using var host = new HeadlessGameHost();
        using var game = new MouseAndEnabledGame(host);
        host.RunFrames(game, 10);

        Assert.True(game.Verified);
    }

    [Fact]
    public void TabNavigationAndKeyboardActivationRespectFocusAndModifiers()
    {
        using var host = new HeadlessGameHost();
        using var game = new KeyboardActivationGame(host);
        host.RunFrames(game, 12);

        Assert.True(game.Verified);
    }

    [Fact]
    public void SteadyStateUpdateAllocatesZeroBytes()
    {
        using var host = new HeadlessGameHost();
        using var game = new SteadyStateGame();
        host.RunFrames(game, 25);

        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    private sealed class TrackingClickableContainer : ClickableContainer
    {
        public int ActivatedCount { get; private set; }

        public int VisualStateUpdateCount { get; private set; }

        public bool? LastEnabledNotification { get; private set; }

        protected override void OnActivated()
        {
            ActivatedCount++;
            base.OnActivated();
        }

        protected override void OnEnabledChanged(bool enabled)
        {
            LastEnabledNotification = enabled;
            base.OnEnabledChanged(enabled);
        }

        protected override void UpdateVisualState()
        {
            VisualStateUpdateCount++;
            base.UpdateVisualState();
        }
    }

    private sealed class MouseAndEnabledGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TrackingClickableContainer clickable = new()
        {
            Position = new Vector2(10f, 10f),
            Size = new Vector2(120f, 40f),
        };

        private readonly BindableBool externalEnabled = new(true);
        private int actionCount;
        private int frame;

        public MouseAndEnabledGame(HeadlessGameHost host)
        {
            this.host = host;
            clickable.Action = () => actionCount++;
            clickable.Enabled.BindTo(externalEnabled);
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(clickable);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 1:
                    // Move inside -> hover.
                    host.InjectMouseMove(new Vector2(30f, 25f));
                    break;

                case 2:
                    Assert.True(clickable.IsHovered);
                    Assert.False(clickable.IsPressed);
                    Assert.True(clickable.VisualStateUpdateCount > 0);

                    // Left mouse down inside -> pressed.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 25f));
                    break;

                case 3:
                    Assert.True(clickable.IsPressed);
                    Assert.True(clickable.HasFocus);
                    Assert.Equal(0, actionCount);

                    // Left mouse up inside -> click activates.
                    host.InjectMouseUp(MouseButton.Left, new Vector2(30f, 25f));
                    break;

                case 4:
                    Assert.False(clickable.IsPressed);
                    Assert.Equal(1, actionCount);
                    Assert.Equal(1, clickable.ActivatedCount);

                    // Right click must NOT activate.
                    host.InjectMouseDown(MouseButton.Right, new Vector2(30f, 25f));
                    host.InjectMouseUp(MouseButton.Right, new Vector2(30f, 25f));
                    break;

                case 5:
                    Assert.Equal(1, actionCount);

                    // Mouse down inside, release outside -> must NOT activate and clears IsPressed.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 25f));
                    break;

                case 6:
                    Assert.True(clickable.IsPressed);
                    host.InjectMouseMove(new Vector2(300f, 300f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(300f, 300f));
                    break;

                case 7:
                    Assert.False(clickable.IsPressed);
                    Assert.False(clickable.IsHovered);
                    Assert.Equal(1, actionCount);

                    // Disable via bound BindableBool -> clears focus on frame update and blocks activation.
                    externalEnabled.Value = false;
                    Assert.False(clickable.Enabled.Value);
                    Assert.False(clickable.AcceptsFocus);
                    Assert.False(clickable.LastEnabledNotification);
                    Assert.False(clickable.TriggerClick());

                    host.InjectMouseMove(new Vector2(30f, 25f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 25f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(30f, 25f));
                    break;

                case 8:
                    Assert.Equal(1, actionCount);
                    Assert.False(clickable.IsPressed);
                    Assert.False(clickable.HasFocus);

                    // Re-enable -> programmatic TriggerClick and mouse click work again.
                    externalEnabled.Value = true;
                    Assert.True(clickable.LastEnabledNotification);
                    Assert.True(clickable.TriggerClick());
                    Assert.Equal(2, actionCount);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class KeyboardActivationGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TrackingClickableContainer first = new() { Size = new Vector2(100f, 30f) };
        private readonly TrackingClickableContainer disabledMiddle = new() { Position = new Vector2(0f, 40f), Size = new Vector2(100f, 30f) };
        private readonly TrackingClickableContainer third = new() { Position = new Vector2(0f, 80f), Size = new Vector2(100f, 30f) };

        private int frame;

        public KeyboardActivationGame(HeadlessGameHost host)
        {
            this.host = host;
            disabledMiddle.Enabled.Value = false;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.AddRange([first, disabledMiddle, third]);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 1:
                    // Unfocused Enter must not activate anything.
                    host.InjectKeyDown(Key.Enter);
                    host.InjectKeyUp(Key.Enter);
                    break;

                case 2:
                    Assert.Equal(0, first.ActivatedCount);
                    Assert.Equal(0, third.ActivatedCount);

                    // Tab focuses first.
                    host.InjectKeyDown(Key.Tab);
                    host.InjectKeyUp(Key.Tab);
                    break;

                case 3:
                    Assert.True(first.HasFocus);
                    host.InjectKeyDown(Key.Enter);
                    break;

                case 4:
                    Assert.True(first.IsPressed);
                    Assert.Equal(1, first.ActivatedCount);

                    // Repeat Enter must not double-activate.
                    host.InjectKeyDown(Key.Enter, repeat: true);
                    break;

                case 5:
                    Assert.Equal(1, first.ActivatedCount);
                    host.InjectKeyUp(Key.Enter);
                    break;

                case 6:
                    Assert.False(first.IsPressed);

                    // Ctrl+Enter must not trigger activation.
                    host.InjectKeyDown(Key.ControlLeft, KeyModifiers.Control);
                    host.InjectKeyDown(Key.Enter, KeyModifiers.Control);
                    host.InjectKeyUp(Key.Enter, KeyModifiers.Control);
                    host.InjectKeyUp(Key.ControlLeft, KeyModifiers.None);
                    break;

                case 7:
                    Assert.Equal(1, first.ActivatedCount);

                    // Tab skips disabledMiddle and focuses third.
                    host.InjectKeyDown(Key.Tab);
                    host.InjectKeyUp(Key.Tab);
                    break;

                case 8:
                    Assert.False(disabledMiddle.HasFocus);
                    Assert.True(third.HasFocus);

                    // Space activates third.
                    host.InjectKeyDown(Key.Space);
                    break;

                case 9:
                    Assert.True(third.IsPressed);
                    Assert.Equal(1, third.ActivatedCount);

                    // Losing focus clears IsPressed even without KeyUp.
                    host.InjectKeyDown(Key.Tab, KeyModifiers.Shift);
                    host.InjectKeyUp(Key.Tab, KeyModifiers.Shift);
                    break;

                case 10:
                    Assert.False(third.IsPressed);
                    Assert.True(first.HasFocus);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class SteadyStateGame : Game
    {
        private readonly ClickableContainer button = new() { Size = new Vector2(100f, 36f) };
        private int frameCount;

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            Root.Add(button);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                button.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
