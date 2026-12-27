using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class CheckboxAndToggleSwitchTests
{
    [Fact]
    public void CheckboxSupportsPointerKeyboardBindableSyncDisabledGatingAndLabel()
    {
        using var host = new HeadlessGameHost();
        using var game = new CheckboxBehaviorGame(host);
        host.RunFrames(game, 12);

        Assert.True(game.Verified);
    }

    [Fact]
    public void ToggleSwitchSupportsPointerKeyboardThumbTravelDisabledGatingAndBindableSync()
    {
        using var host = new HeadlessGameHost();
        using var game = new ToggleSwitchBehaviorGame(host);
        host.RunFrames(game, 12);

        Assert.True(game.Verified);
    }

    [Fact]
    public void CustomToggleFactoriesDisposalAndZeroSteadyStateAllocationsWork()
    {
        using var host = new HeadlessGameHost();
        using var game = new CustomToggleAndAllocationGame();
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    private sealed class CheckboxBehaviorGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly BindableBool external = new(false);
        private readonly Checkbox checkbox = new()
        {
            Position = new Vector2(20f, 20f),
            LabelText = "Accept terms",
        };

        private int frame;

        public CheckboxBehaviorGame(HeadlessGameHost host)
        {
            this.host = host;
            checkbox.Current = external;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(checkbox);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.Same(external, checkbox.Current);
                    Assert.False(checkbox.Value);
                    Assert.NotNull(checkbox.Box);
                    Assert.NotNull(checkbox.Checkmark);
                    Assert.NotNull(checkbox.Label);
                    Assert.NotNull(checkbox.FocusIndicator);
                    Assert.Equal("Accept terms", checkbox.Label.Text);
                    Assert.Equal(1f, checkbox.Label.Alpha);
                    Assert.Equal(0f, checkbox.Checkmark.Alpha);
                    Assert.Equal(0f, checkbox.FocusIndicator.Alpha);

                    // Click checkbox indicator -> toggles to true and focuses.
                    host.InjectMouseMove(new Vector2(30f, 30f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 30f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(30f, 30f));
                    break;

                case 3:
                    Assert.True(external.Value);
                    Assert.True(checkbox.HasFocus);
                    Assert.Equal(1f, checkbox.Checkmark!.Alpha);
                    Assert.Equal(1f, checkbox.FocusIndicator!.Alpha);

                    // Keyboard Space toggles back to false.
                    host.InjectKeyDown(Key.Space);
                    host.InjectKeyUp(Key.Space);
                    break;

                case 4:
                    Assert.False(external.Value);
                    Assert.Equal(0f, checkbox.Checkmark!.Alpha);

                    // Keyboard Enter toggles to true.
                    host.InjectKeyDown(Key.Enter);
                    host.InjectKeyUp(Key.Enter);
                    break;

                case 5:
                    Assert.True(external.Value);

                    // Disabled blocks pointer, keyboard, and programmatic Toggle().
                    external.Disabled = true;
                    Assert.False(checkbox.AcceptsFocus);
                    Assert.False(checkbox.Toggle());
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 30f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(30f, 30f));
                    host.InjectKeyDown(Key.Space);
                    host.InjectKeyUp(Key.Space);
                    break;

                case 6:
                    Assert.True(external.Value);
                    Assert.Equal(0f, checkbox.FocusIndicator!.Alpha);

                    // Clearing label hides SpriteText cleanly.
                    checkbox.LabelText = string.Empty;
                    Assert.Equal(0f, checkbox.Label!.Alpha);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class ToggleSwitchBehaviorGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly BindableBool external = new(false);
        private readonly ToggleSwitch toggle = new()
        {
            Position = new Vector2(20f, 20f),
            LabelText = "Dark mode",
        };

        private float offThumbX;
        private int frame;

        public ToggleSwitchBehaviorGame(HeadlessGameHost host)
        {
            this.host = host;
            toggle.Current = external;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(toggle);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.NotNull(toggle.Track);
                    Assert.NotNull(toggle.Thumb);
                    Assert.NotNull(toggle.FocusIndicator);
                    offThumbX = toggle.Thumb.Position.X;
                    Assert.Equal(toggle.ThumbPadding, offThumbX, 3);
                    Assert.Equal(ColorInfo.SingleColor(toggle.OffTrackColor), toggle.Track.Color);

                    // Click track -> turns on and slides thumb right.
                    host.InjectMouseMove(new Vector2(40f, 30f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 30f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 30f));
                    break;

                case 3:
                    Assert.True(external.Value);
                    Assert.True(toggle.HasFocus);
                    Assert.True(toggle.Thumb!.Position.X > offThumbX + 10f);
                    Assert.Equal(ColorInfo.SingleColor(toggle.OnTrackColor), toggle.Track!.Color);
                    Assert.Equal(1f, toggle.FocusIndicator!.Alpha);

                    // External bindable change updates switch immediately.
                    external.Value = false;
                    Assert.Equal(offThumbX, toggle.Thumb.Position.X, 3);

                    // Keyboard Space turns it back on.
                    host.InjectKeyDown(Key.Space);
                    host.InjectKeyUp(Key.Space);
                    break;

                case 4:
                    Assert.True(external.Value);

                    // Disabled blocks toggling.
                    external.Disabled = true;
                    Assert.False(toggle.Toggle());
                    Assert.Equal(ColorInfo.SingleColor(toggle.DisabledTrackColor), toggle.Track!.Color);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class CustomCheckbox : Checkbox
    {
        protected override Drawable CreateBox() => new Box { RelativeSizeAxes = Axes.Both, Alpha = 0.7f };

        protected override Drawable CreateCheckmark() => new Box { Size = new Vector2(6f, 6f) };

        protected override Drawable? CreateFocusIndicator() => null;
    }

    private sealed class CustomToggleSwitch : ToggleSwitch
    {
        protected override Drawable CreateTrack() => new Box { RelativeSizeAxes = Axes.Both, Alpha = 0.8f };

        protected override Drawable CreateThumb() => new Box();

        protected override Drawable? CreateFocusIndicator() => null;
    }

    private sealed class CustomToggleAndAllocationGame : Game
    {
        private readonly BindableBool external = new(true);
        private readonly CustomCheckbox checkbox = new() { LabelText = "Custom CB" };
        private readonly CustomToggleSwitch toggle = new() { Position = new Vector2(0f, 32f), LabelText = "Custom TS" };

        private int frame;

        public bool Verified { get; private set; }

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            checkbox.Current = external;
            toggle.Current = external;
            Root.AddRange([checkbox, toggle]);
        }

        protected override void Update()
        {
            frame++;

            if (frame == 2)
            {
                Assert.Null(checkbox.FocusIndicator);
                Assert.Null(toggle.FocusIndicator);
                Assert.Equal(0.7f, checkbox.Box!.Alpha);
                Assert.Equal(0.8f, toggle.Track!.Alpha);
            }
            else if (frame == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                checkbox.UpdateSubTree();
                toggle.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
            else if (frame == 18)
            {
                var externalNotifications = 0;
                external.ValueChanged += _ => externalNotifications++;
                Root.Remove(checkbox, disposeImmediately: true);
                Root.Remove(toggle, disposeImmediately: true);
                external.Value = false;
                Assert.Equal(1, externalNotifications);
                Verified = true;
            }
        }
    }
}
