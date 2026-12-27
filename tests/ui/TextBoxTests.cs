using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class TextBoxTests
{
    private static KeyModifiers primaryShortcutModifier
        => OperatingSystem.IsMacOS() ? KeyModifiers.Super : KeyModifiers.Control;

    private static KeyModifiers wordNavigationModifier
        => OperatingSystem.IsMacOS() ? KeyModifiers.Alt : KeyModifiers.Control;

    private static Key primaryShortcutKey
        => OperatingSystem.IsMacOS() ? Key.SuperLeft : Key.ControlLeft;

    private static Key wordNavigationKey
        => OperatingSystem.IsMacOS() ? Key.AltLeft : Key.ControlLeft;

    [Fact]
    public void UnicodeEditingNavigationSelectionAndLengthLimitWorkDeterministically()
    {
        using var host = new HeadlessGameHost();
        using var game = new UnicodeAndNavigationGame(host);
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
    }

    [Fact]
    public void MouseClickDragDoubleClickTripleClickAndScrollingWork()
    {
        using var host = new HeadlessGameHost();
        using var game = new MouseAndScrollGame(host);
        host.RunFrames(game, 16);

        Assert.True(game.Verified);
    }

    [Fact]
    public void ClipboardReadOnlyCommitAndBindableSyncBehaveCorrectly()
    {
        using var host = new HeadlessGameHost();
        using var game = new ClipboardAndLifecycleGame(host);
        host.RunFrames(game, 16);

        Assert.True(game.Verified);
    }

    [Fact]
    public void CustomFactoryHooksWorkAndSteadyStateAllocatesZeroBytes()
    {
        using var host = new HeadlessGameHost();
        using var game = new CustomTextBoxAndAllocationGame();
        host.RunFrames(game, 25);

        Assert.True(game.Verified);
        Assert.Equal(0L, game.SteadyStateAllocatedBytes);
    }

    [Fact]
    public void TextBoxUsesNativeRoundedBorderAndSyncsCornerRadiusThicknessAndUnfocusedColor()
    {
        using var host = new HeadlessGameHost();
        using var game = new RoundedTextBoxStyleGame();
        host.RunFrames(game, 4);

        Assert.True(game.Verified);
    }

    private sealed class RoundedTextBoxStyleGame : Game
    {
        private readonly TextBox box = new()
        {
            Size = new Vector2(220f, 38f),
            PlaceholderText = "Search...",
        };

        private int frame;

        public bool Verified { get; private set; }

        protected override void Load() => Root.Add(box);

        protected override void Update()
        {
            frame++;

            if (frame == 1)
            {
                Assert.True(box.Masking);
                Assert.Equal(new CornerRadius(6f), box.CornerRadius);
                Assert.Equal(1.5f, box.BorderThickness);

                var border = Assert.IsType<Container>(box.Border);
                Assert.Empty(border.Children);
                Assert.Equal(box.CornerRadius, border.CornerRadius);
                Assert.Equal(1.5f, border.BorderThickness);
                Assert.Equal(ColorInfo.SingleColor(Color4.WHITE), border.BorderColor);
                Assert.Equal(ColorInfo.SingleColor(box.BorderUnfocusedColor), border.Color);

                // Updating CornerRadius, BorderThickness, and BorderUnfocusedColor propagates cleanly.
                var customRadius = new CornerRadius(12f, 12f, 4f, 4f);
                box.CornerRadius = customRadius;
                box.BorderThickness = 2.5f;
                box.BorderUnfocusedColor = Color4.GRAY;

                Assert.Equal(customRadius, border.CornerRadius);
                Assert.Equal(2.5f, border.BorderThickness);
                Assert.Equal(ColorInfo.SingleColor(Color4.GRAY), border.Color);
                Verified = true;
            }
        }
    }

    private sealed class UnicodeAndNavigationGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TextBox box = new()
        {
            Position = new Vector2(10f, 10f),
            Size = new Vector2(220f, 36f),
            PlaceholderText = "Type here...",
        };

        private int frame;

        public UnicodeAndNavigationGame(HeadlessGameHost host)
        {
            this.host = host;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(box);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 1:
                    Assert.NotNull(box.PlaceholderLabel);
                    Assert.Equal(1f, box.PlaceholderLabel.Alpha);
                    Assert.True(box.RequestsTextInput);

                    // Click to focus.
                    host.InjectMouseMove(new Vector2(30f, 25f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(30f, 25f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(30f, 25f));
                    break;

                case 2:
                    Assert.True(box.HasFocus);

                    // Insert ASCII + non-BMP emoji (2 UTF-16 chars).
                    host.InjectTextInput("hi \U0001F600 world");
                    break;

                case 3:
                    Assert.Equal("hi \U0001F600 world", box.Text);
                    Assert.Equal("hi \U0001F600 world", box.Current.Value);
                    Assert.Equal(0f, box.PlaceholderLabel!.Alpha);
                    Assert.Equal(11, box.CaretIndex);

                    // Mid-surrogate index (4 is inside U+1F600 at [3..5]) snaps safely to 3.
                    box.MoveCaretTo(4);
                    Assert.Equal(3, box.CaretIndex);

                    // Move right once advances over entire surrogate pair (3 -> 5).
                    host.InjectKeyDown(Key.Right);
                    host.InjectKeyUp(Key.Right);
                    break;

                case 4:
                    Assert.Equal(5, box.CaretIndex);

                    // Backspace removes the entire surrogate pair in one step (5 -> 3).
                    host.InjectKeyDown(Key.Backspace);
                    host.InjectKeyUp(Key.Backspace);
                    break;

                case 5:
                    Assert.Equal("hi  world", box.Text);
                    Assert.Equal(3, box.CaretIndex);

                    // Word navigation right moves to end of "world" (9), then Shift+WordLeft selects "world".
                    host.InjectKeyDown(wordNavigationKey, wordNavigationModifier);
                    host.InjectKeyDown(Key.Right, wordNavigationModifier);
                    host.InjectKeyUp(Key.Right, wordNavigationModifier);
                    host.InjectKeyDown(Key.Left, wordNavigationModifier | KeyModifiers.Shift);
                    host.InjectKeyUp(Key.Left, wordNavigationModifier | KeyModifiers.Shift);
                    host.InjectKeyUp(wordNavigationKey, KeyModifiers.None);
                    break;

                case 6:
                    Assert.True(box.HasSelection);
                    Assert.Equal("world", box.SelectedText);

                    // Typing replaces selection.
                    host.InjectTextInput("earth");
                    break;

                case 7:
                    Assert.Equal("hi  earth", box.Text);
                    Assert.False(box.HasSelection);

                    // Word-backspace deletes "earth".
                    host.InjectKeyDown(wordNavigationKey, wordNavigationModifier);
                    host.InjectKeyDown(Key.Backspace, wordNavigationModifier);
                    host.InjectKeyUp(Key.Backspace, wordNavigationModifier);
                    host.InjectKeyUp(wordNavigationKey, KeyModifiers.None);
                    break;

                case 8:
                    Assert.Equal("hi  ", box.Text);

                    // LengthLimit counts Runes and never splits surrogate pairs.
                    box.Text = "A";
                    box.LengthLimit = 2;
                    host.InjectTextInput("\U0001F600Z"); // 2 runes supplied, only 1 fits.
                    break;

                case 9:
                    Assert.Equal("A\U0001F600", box.Text);

                    // Home + Delete removes 'A'.
                    host.InjectKeyDown(Key.Home);
                    host.InjectKeyUp(Key.Home);
                    host.InjectKeyDown(Key.Delete);
                    host.InjectKeyUp(Key.Delete);
                    break;

                case 10:
                    Assert.Equal("\U0001F600", box.Text);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class MouseAndScrollGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TextBox box = new()
        {
            Position = new Vector2(0f, 0f),
            Size = new Vector2(120f, 36f),
            Text = "alpha beta gamma delta epsilon zeta",
        };

        private int frame;

        public MouseAndScrollGame(HeadlessGameHost host)
        {
            this.host = host;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(box);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    // Caret started at end of long string -> scrolled horizontally to keep caret visible.
                    Assert.True(box.ScrollOffset > 0f);

                    // Click near left edge -> moves caret near start and scrolls back.
                    host.InjectMouseMove(new Vector2(12f, 18f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(12f, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(12f, 18f));
                    break;

                case 3:
                    Assert.True(box.HasFocus);
                    Assert.True(box.CaretIndex < box.Text.Length);

                    // Double-click inside "beta" (far from previous click at x=12) selects "beta".
                    box.MoveCaretTo(0);
                    var betaMidX = box.TextLabel!.ToScreenSpace(new Vector2(box.TextLabel.GetCaretX(8), 0f)).X;
                    host.InjectMouseMove(new Vector2(betaMidX, 18f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(betaMidX, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(betaMidX, 18f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(betaMidX, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(betaMidX, 18f));
                    break;

                case 4:
                    Assert.Equal("beta", box.SelectedText);

                    // Triple-click selects all text.
                    var clickX = box.TextLabel!.ToScreenSpace(new Vector2(box.TextLabel.GetCaretX(8), 0f)).X;
                    host.InjectMouseDown(MouseButton.Left, new Vector2(clickX, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(clickX, 18f));
                    break;

                case 5:
                    Assert.Equal(box.Text, box.SelectedText);

                    // Drag from index 0 to index 5 selects "alpha".
                    box.MoveCaretTo(0);
                    var startX = box.TextLabel!.ToScreenSpace(new Vector2(box.TextLabel.GetCaretX(0), 0f)).X;
                    var endX = box.TextLabel.ToScreenSpace(new Vector2(box.TextLabel.GetCaretX(5), 0f)).X;
                    host.InjectMouseMove(new Vector2(startX, 18f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(startX, 18f));
                    host.InjectMouseMove(new Vector2(endX, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(endX, 18f));
                    break;

                case 6:
                    Assert.Equal("alpha", box.SelectedText);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class ClipboardAndLifecycleGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TextBox box = new()
        {
            Size = new Vector2(200f, 36f),
            CommitOnFocusLost = true,
            ReleaseFocusOnCommit = true,
        };

        private readonly Bindable<string> boundModel = new("initial");
        private int commitCount;
        private int frame;

        public ClipboardAndLifecycleGame(HeadlessGameHost host)
        {
            this.host = host;
            box.Current.BindTo(boundModel);
            box.OnCommit += (_, _) => commitCount++;
        }

        public bool Verified { get; private set; }

        protected override void Load()
        {
            Root.Add(box);
            host.InjectWindowFocus(true);
        }

        protected override void Update()
        {
            frame++;

            switch (frame)
            {
                case 2:
                    Assert.Equal("initial", box.Text);

                    // Focus box, SelectAll + Copy, then Cut, then Paste multiline sanitized text.
                    host.InjectMouseMove(new Vector2(20f, 18f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(20f, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(20f, 18f));
                    break;

                case 3:
                    host.InjectKeyDown(primaryShortcutKey, primaryShortcutModifier);
                    host.InjectKeyDown(Key.A, primaryShortcutModifier);
                    host.InjectKeyUp(Key.A, primaryShortcutModifier);
                    host.InjectKeyDown(Key.C, primaryShortcutModifier);
                    host.InjectKeyUp(Key.C, primaryShortcutModifier);
                    host.InjectKeyUp(primaryShortcutKey, KeyModifiers.None);
                    break;

                case 4:
                    Assert.Equal("initial", Clipboard.GetText());

                    host.InjectKeyDown(primaryShortcutKey, primaryShortcutModifier);
                    host.InjectKeyDown(Key.X, primaryShortcutModifier);
                    host.InjectKeyUp(Key.X, primaryShortcutModifier);
                    host.InjectKeyUp(primaryShortcutKey, KeyModifiers.None);
                    break;

                case 5:
                    Assert.Equal(string.Empty, box.Text);
                    Assert.Equal(string.Empty, boundModel.Value);

                    Clipboard.SetText("hello\r\nworld");
                    host.InjectKeyDown(primaryShortcutKey, primaryShortcutModifier);
                    host.InjectKeyDown(Key.V, primaryShortcutModifier);
                    host.InjectKeyUp(Key.V, primaryShortcutModifier);
                    host.InjectKeyUp(primaryShortcutKey, KeyModifiers.None);
                    break;

                case 6:
                    Assert.Equal("helloworld", box.Text);

                    // ReadOnly allows Copy, blocks Cut/Paste/TextInput.
                    box.ReadOnly = true;
                    Assert.False(box.RequestsTextInput);
                    box.SelectAll();
                    Assert.True(box.Copy());
                    Assert.False(box.Cut());
                    Assert.False(box.Paste());
                    host.InjectTextInput("blocked");
                    break;

                case 7:
                    Assert.Equal("helloworld", box.Text);

                    // Enter commits and releases focus (ReleaseFocusOnCommit = true).
                    box.ReadOnly = false;
                    host.InjectKeyDown(Key.Enter);
                    host.InjectKeyUp(Key.Enter);
                    break;

                case 8:
                    Assert.Equal(1, commitCount);
                    Assert.False(box.HasFocus);

                    // Focus again then click outside -> CommitOnFocusLost fires.
                    host.InjectMouseDown(MouseButton.Left, new Vector2(20f, 18f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(20f, 18f));
                    break;

                case 9:
                    Assert.True(box.HasFocus);
                    host.InjectMouseMove(new Vector2(350f, 350f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(350f, 350f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(350f, 350f));
                    break;

                case 10:
                    Assert.False(box.HasFocus);
                    Assert.Equal(2, commitCount);
                    Verified = true;
                    break;
            }
        }
    }

    private sealed class CustomTextBox : TextBox
    {
        public bool CustomStateCalled { get; private set; }

        protected override Drawable CreateBackground()
            => new Box { RelativeSizeAxes = Axes.Both, Alpha = 0.75f };

        protected override Drawable? CreateBorder() => null;

        protected override void UpdateVisualState()
        {
            CustomStateCalled = true;
            base.UpdateVisualState();
        }
    }

    private sealed class CustomTextBoxAndAllocationGame : Game
    {
        private readonly CustomTextBox box = new()
        {
            Size = new Vector2(200f, 36f),
            Text = "steady",
        };

        private int frameCount;

        public bool Verified { get; private set; }

        public long SteadyStateAllocatedBytes { get; private set; } = -1;

        protected override void Load()
        {
            Root.Add(box);
        }

        protected override void Update()
        {
            frameCount++;

            if (frameCount == 2)
            {
                Assert.True(box.CustomStateCalled);
                Assert.Null(box.Border);
                Assert.Equal(0.75f, box.Background!.Alpha);
                Verified = true;
            }
            else if (frameCount == 15)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                box.UpdateSubTree();
                var after = GC.GetAllocatedBytesForCurrentThread();
                SteadyStateAllocatedBytes = after - before;
            }
        }
    }
}
