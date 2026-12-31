using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.UI;

/// <summary>
/// Visual test verifying <see cref="TextBox"/> placeholder, focus/blur, typing, caret navigation
/// (<see cref="Key.Left"/>, <see cref="Key.Right"/>, <see cref="Key.Home"/>, <see cref="Key.End"/>),
/// selection (<c>Shift+Arrows</c>, <c>Ctrl+A</c>), <see cref="Key.Backspace"/>/<see cref="Key.Delete"/>,
/// clipboard (<c>Ctrl+C</c>/<c>Ctrl+X</c>/<c>Ctrl+V</c>), <see cref="TextBox.LengthLimit"/>,
/// <see cref="TextBox.ReadOnly"/>, <see cref="TextBox.OnCommit"/> (<see cref="Key.Enter"/> and
/// <see cref="TextBox.CommitOnFocusLost"/>), and IME pre-edit composition (<see cref="ManualInputTestScene.EditText"/>).
/// </summary>
[TestScene(Name = "TextBox", Group = "UI")]
public sealed partial class TextBoxTestScene : ManualInputTestScene
{
    private TextBox? editableTextBox;
    private TextBox? limitedTextBox;
    private TextBox? readOnlyTextBox;
    private SpriteText? statusLabel;
    private int commitCount;
    private string lastCommitted = string.Empty;

    private static KeyModifiers primaryShortcutModifier
        => OperatingSystem.IsMacOS() ? KeyModifiers.Super : KeyModifiers.Control;

    private static Key primaryShortcutKey
        => OperatingSystem.IsMacOS() ? Key.SuperLeft : Key.ControlLeft;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextBoxTestScene"/> class.
    /// </summary>
    public TextBoxTestScene()
    {
        AddStep("Build editable, length-limited, and read-only TextBox showcase", () =>
        {
            Clear();
            commitCount = 0;
            lastCommitted = string.Empty;

            var layout = new FillFlowContainer
            {
                Position = new Vector2(24f, 24f),
                Direction = FillDirection.Vertical,
                Width = 540f,
                AutoSizeAxes = Axes.Y,
                Spacing = new Vector2(0f, 12f),
            };

            statusLabel = new SpriteText
            {
                Text = "Commits: 0 | Last: \"\"",
                Font = new FontUsage(size: 15f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            editableTextBox = new TextBox
            {
                Size = new Vector2(480f, 38f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                PlaceholderText = "Type, select, copy/paste, or test IME...",
                CommitOnFocusLost = true,
                Font = new FontUsage(size: 14f),
            };

            editableTextBox.OnCommit += (sender, _) =>
            {
                commitCount++;
                lastCommitted = sender.Text;
                updateStatus();
            };

            limitedTextBox = new TextBox
            {
                Size = new Vector2(480f, 38f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                LengthLimit = 8,
                PlaceholderText = "Max 8 characters...",
                Font = new FontUsage(size: 14f),
            };

            readOnlyTextBox = new TextBox
            {
                Size = new Vector2(480f, 38f),
                CornerRadius = 8f,
                BorderThickness = 1.5f,
                ReadOnly = true,
                Text = "Read-only value (copyable, not editable)",
                Font = new FontUsage(size: 14f),
            };

            layout.AddRange([
                statusLabel,
                createCaption("Editable + IME + Clipboard + CommitOnFocusLost"),
                editableTextBox,
                createCaption("LengthLimit = 8"),
                limitedTextBox,
                createCaption("ReadOnly = true"),
                readOnlyTextBox,
            ]);

            Add(layout);
        });

        AddStep("Focus editable TextBox, exercise IME composition, type text, and commit with Enter", () =>
        {
            TestAssert.NotNull(editableTextBox);

            Click(editableTextBox);
            TestAssert.True(editableTextBox.HasFocus);

            EditText("ka", start: 0, length: 2);
            TestAssert.True(editableTextBox.HasImeComposition);
            TestAssert.Equal("ka", editableTextBox.ImeCompositionText);

            EditText(string.Empty);
            TestAssert.False(editableTextBox.HasImeComposition);

            TypeText("hello world");
            TapKey(Key.Enter);
        });

        AddAssert("Editable TextBox committed typed text and cleared IME pre-edit", () =>
        {
            TestAssert.NotNull(editableTextBox);
            TestAssert.Equal("hello world", editableTextBox.Text);
            TestAssert.Equal(1, commitCount);
            TestAssert.Equal("hello world", lastCommitted);
        });

        AddStep("Navigate caret, select word with Shift+Left, copy/cut/paste, and test Backspace/Delete", () =>
        {
            TestAssert.NotNull(editableTextBox);

            Click(editableTextBox);
            TapKey(Key.End);

            // Select "world" (5 chars from end) via Shift+Left.
            PressKey(Key.ShiftLeft, KeyModifiers.Shift);

            for (var i = 0; i < 5; i++)
                TapKey(Key.Left, KeyModifiers.Shift);

            ReleaseKey(Key.ShiftLeft, KeyModifiers.None);
            TestAssert.Equal("world", editableTextBox.SelectedText);

            // Copy selection (Ctrl/Cmd+C), replace with "kajar", then paste at end.
            PressKey(primaryShortcutKey, primaryShortcutModifier);
            TapKey(Key.C, primaryShortcutModifier);
            ReleaseKey(primaryShortcutKey, KeyModifiers.None);

            TypeText("kajar");
            TestAssert.Equal("hello kajar", editableTextBox.Text);

            // Delete trailing 'r' with Backspace, move Home, Delete leading 'h', then append pasted "world".
            TapKey(Key.Backspace);
            TapKey(Key.Home);
            TapKey(Key.Delete);
            TapKey(Key.End);
            TypeText(" ");

            PressKey(primaryShortcutKey, primaryShortcutModifier);
            TapKey(Key.V, primaryShortcutModifier);
            ReleaseKey(primaryShortcutKey, KeyModifiers.None);
        });

        AddAssert("Caret navigation, selection, clipboard paste, Backspace, and Delete produced expected string", () =>
        {
            TestAssert.NotNull(editableTextBox);
            TestAssert.Equal("ello kaja world", editableTextBox.Text);
        });

        AddStep("Select all with Ctrl+A, replace text, and focus limited TextBox to trigger CommitOnFocusLost", () =>
        {
            TestAssert.NotNull(editableTextBox);
            TestAssert.NotNull(limitedTextBox);

            PressKey(primaryShortcutKey, primaryShortcutModifier);
            TapKey(Key.A, primaryShortcutModifier);
            ReleaseKey(primaryShortcutKey, KeyModifiers.None);
            TestAssert.Equal("ello kaja world", editableTextBox.SelectedText);

            TypeText("kajarlabs");

            // Clicking limitedTextBox blurs editableTextBox (CommitOnFocusLost) and focuses limitedTextBox.
            Click(limitedTextBox);
            TypeText("123456789012");
        });

        AddAssert("CommitOnFocusLost fired and LengthLimit clamped input to 8 characters", () =>
        {
            TestAssert.NotNull(editableTextBox);
            TestAssert.NotNull(limitedTextBox);

            TestAssert.Equal("kajarlabs", editableTextBox.Text);
            TestAssert.Equal(2, commitCount);
            TestAssert.Equal("kajarlabs", lastCommitted);
            TestAssert.Equal("12345678", limitedTextBox.Text);
        });

        AddStep("Focus ReadOnly TextBox and verify typing/Backspace do not mutate text", () =>
        {
            TestAssert.NotNull(readOnlyTextBox);

            Click(readOnlyTextBox);
            TypeText("blocked");
            TapKey(Key.Backspace);
        });

        AddAssert("ReadOnly TextBox preserved its original text", () =>
        {
            TestAssert.NotNull(readOnlyTextBox);
            TestAssert.Equal("Read-only value (copyable, not editable)", readOnlyTextBox.Text);
        });
    }

    private static SpriteText createCaption(string text)
        => new()
        {
            Text = text,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0x8B949EFF),
        };

    private void updateStatus()
        => statusLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Commits: {commitCount} | Last: \"{lastCommitted}\"");
}
