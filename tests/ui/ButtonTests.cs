using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class ButtonTests
{
    [Fact]
    public void ButtonManagesTextContentIsolationAndHoverPressFocusDisabledStates()
    {
        using var host = new HeadlessGameHost();
        using var game = new ButtonBehaviorGame(host);
        host.RunFrames(game, 10);

        Assert.True(game.Verified);
    }

    [Fact]
    public void ButtonSupportsVirtualHookCustomizationAndZeroSteadyStateAllocations()
    {
        using var host = new HeadlessGameHost();
        using var game = new CustomizedButtonAndAllocationGame();
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    [Fact]
    public void ButtonUsesNativeRoundedFocusBorderAndSyncsCornerRadiusAndThickness()
    {
        using var host = new HeadlessGameHost();
        using var game = new RoundedButtonStyleGame();
        host.RunFrames(game, 4);

        Assert.True(game.Verified);
    }

    private sealed class RoundedButtonStyleGame : Game
    {
        private readonly Button button = new()
        {
            Size = new Vector2(160f, 40f),
            Text = "Rounded",
        };

        private int frame;

        public bool Verified { get; private set; }

        protected override void Load() => Root.Add(button);

        protected override void Update()
        {
            frame++;

            if (frame == 1)
            {
                Assert.True(button.Masking);
                Assert.Equal(new CornerRadius(6f), button.CornerRadius);
                Assert.Equal(2f, button.FocusBorderThickness);

                var indicator = Assert.IsType<Container>(button.FocusIndicator);
                Assert.Empty(indicator.Children);
                Assert.Equal(button.CornerRadius, indicator.CornerRadius);
                Assert.Equal(2f, indicator.BorderThickness);
                Assert.Equal(ColorInfo.SingleColor(Color4.WHITE), indicator.BorderColor);

                // Dynamic updates propagate cleanly to default native focus border.
                var asymmetric = new CornerRadius(14f, 6f, 14f, 2f);
                button.CornerRadius = asymmetric;
                button.FocusBorderThickness = 3f;
                Assert.Equal(asymmetric, indicator.CornerRadius);
                Assert.Equal(3f, indicator.BorderThickness);

                Assert.Throws<ArgumentOutOfRangeException>(() => button.FocusBorderThickness = -1f);
                Assert.Throws<ArgumentOutOfRangeException>(() => button.FocusBorderThickness = float.NaN);
                Verified = true;
            }
        }
    }

    private sealed class ButtonBehaviorGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly Button button = new()
        {
            Position = new Vector2(20f, 20f),
            Text = "Start",
            Font = new FontUsage(size: 18f),
        };

        private readonly Box userChild = new()
        {
            Size = new Vector2(8f, 8f),
        };

        private int clicks;
        private int frame;

        public ButtonBehaviorGame(HeadlessGameHost host)
        {
            this.host = host;
            button.Action = () => clicks++;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            button.Add(userChild);
            Root.Add(button);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 1:
                    Assert.NotNull(button.Background);
                    Assert.NotNull(button.Label);
                    Assert.NotNull(button.FocusIndicator);
                    Assert.Equal(button.DrawSize, button.Background.DrawSize);
                    Assert.Equal(button.DrawSize, button.FocusIndicator.DrawSize);
                    Assert.Equal("Start", button.Label.Text);
                    Assert.Equal(18f, button.Label.Font.Size);
                    Assert.Equal(button.BackgroundColor, button.Background.Color);
                    Assert.Equal(button.TextColor, button.Label.Color);
                    Assert.Equal(0f, button.FocusIndicator.Alpha);

                    // Content redirection preserves internal chrome when user Children are cleared.
                    Assert.Single(button.Children);
                    Assert.Same(userChild, button.Children[0]);
                    button.Clear();
                    Assert.Empty(button.Children);
                    Assert.Same(button.Background, button.Background);
                    Assert.NotNull(button.Label);
                    Assert.Same(Root, button.Parent);

                    // Dynamic text/font updates propagate to Label.
                    button.Text = "Continue";
                    button.Font = new FontUsage(size: 20f);
                    Assert.Equal("Continue", button.Label.Text);
                    Assert.Equal(20f, button.Label.Font.Size);

                    host.InjectMouseMove(new Vector2(40f, 35f));
                    break;

                case 2:
                    Assert.Equal(button.HoverColor, button.Background!.Color);
                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 35f));
                    break;

                case 3:
                    Assert.Equal(button.PressedColor, button.Background!.Color);
                    Assert.True(button.HasFocus);
                    Assert.Equal(1f, button.FocusIndicator!.Alpha);
                    Assert.Equal(button.FocusColor, button.FocusIndicator.Color);
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 35f));
                    break;

                case 4:
                    Assert.Equal(1, clicks);
                    Assert.Equal(button.HoverColor, button.Background!.Color);
                    Assert.Equal(1f, button.FocusIndicator!.Alpha);

                    // Disable button while hovered & focused.
                    button.Enabled.Value = false;
                    Assert.Equal(button.DisabledColor, button.Background.Color);
                    Assert.Equal(button.DisabledTextColor, button.Label!.Color);
                    Assert.Equal(0f, button.FocusIndicator.Alpha);

                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 35f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 35f));
                    break;

                case 5:
                    Assert.Equal(1, clicks);
                    Assert.False(button.HasFocus);

                    // Move out and re-enable -> resting state.
                    host.InjectMouseMove(new Vector2(400f, 400f));
                    button.Enabled.Value = true;
                    break;

                case 6:
                    Assert.Equal(button.BackgroundColor, button.Background!.Color);
                    Assert.Equal(button.TextColor, button.Label!.Color);
                    Assert.Equal(0f, button.FocusIndicator!.Alpha);

                    // Keyboard focus + Space activation.
                    host.InjectKeyDown(Key.Tab);
                    host.InjectKeyUp(Key.Tab);
                    break;

                case 7:
                    Assert.True(button.HasFocus);
                    Assert.Equal(1f, button.FocusIndicator!.Alpha);
                    host.InjectKeyDown(Key.Space);
                    host.InjectKeyUp(Key.Space);
                    break;

                case 8:
                    Assert.Equal(2, clicks);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class CustomizedButton : Button
    {
        public bool CustomStateHookCalled { get; private set; }

        protected override Drawable CreateBackground()
            => new Box
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0.8f,
            };

        protected override SpriteText CreateLabel()
            => new()
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                X = 12f,
            };

        protected override Drawable? CreateFocusIndicator() => null;

        protected override void UpdateVisualState()
        {
            CustomStateHookCalled = true;
            base.UpdateVisualState();
        }
    }

    private sealed class CustomizedButtonAndAllocationGame : Game
    {
        private readonly CustomizedButton button = new()
        {
            Text = "Custom",
            BackgroundColor = Color4.BLUE,
        };

        private int frameCount;

        public bool Verified { get; private set; }

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            Root.Add(button);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 1)
            {
                Assert.True(button.CustomStateHookCalled);
                Assert.Null(button.FocusIndicator);
                Assert.Equal(0.8f, button.Background!.Alpha);
                Assert.Equal(Anchor.CentreLeft, button.Label!.Anchor);
                Assert.Equal(Color4.BLUE, button.Background.Color);
                Verified = true;
            }
            else if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                button.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
