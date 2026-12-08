using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;

namespace kajarlabs.Framework.UI.Tests;

[Collection("SDL")]
public sealed class TextBoxImeTests
{
    [Fact]
    public void ImePreEditUpdatesVisualsWithoutMutatingCurrentAndCommitsOrCancelsCleanly()
    {
        using var host = new HeadlessGameHost();
        using var game = new ImeLifecycleGame(host);
        host.RunFrames(game, 16);

        Assert.True(game.Verified);
    }

    private sealed class TrackingImeTextBox : TextBox
    {
        public List<(RectangleF? Area, float CursorOffset)> TextInputAreaUpdates { get; } = [];

        protected override void UpdateTextInputArea(RectangleF? area, float cursorOffset)
        {
            TextInputAreaUpdates.Add((area, cursorOffset));
            base.UpdateTextInputArea(area, cursorOffset);
        }
    }

    private sealed class ImeLifecycleGame : Game
    {
        private readonly HeadlessGameHost host;
        private readonly TrackingImeTextBox box = new()
        {
            Position = new Vector2(20f, 30f),
            Size = new Vector2(260f, 36f),
            Text = "ab",
        };

        private int frame;
        private float cursorBeforeMove;

        public ImeLifecycleGame(HeadlessGameHost host)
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
                    // Click to focus -> UpdateTextInputArea called with non-null viewport bounds.
                    host.InjectMouseMove(new Vector2(40f, 48f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(40f, 48f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(40f, 48f));
                    break;

                case 3:
                    Assert.True(box.HasFocus);
                    Assert.NotEmpty(box.TextInputAreaUpdates);
                    var (initialArea, initialCursor) = box.TextInputAreaUpdates[^1];
                    Assert.NotNull(initialArea);
                    Assert.True(initialCursor >= 0f);
                    cursorBeforeMove = initialCursor;

                    // Start IME composition "にほん" with sub-selection (0, 3) at end of "ab".
                    box.MoveCaretTo(2);
                    host.InjectTextEditing("にほん", start: 0, length: 3);
                    break;

                case 4:
                    Assert.True(box.HasImeComposition);
                    Assert.Equal("にほん", box.ImeCompositionText);
                    Assert.Equal(0, box.ImeCompositionSelectionStart);
                    Assert.Equal(3, box.ImeCompositionSelectionLength);
                    // Pre-edit must NOT mutate committed Text or Current.Value.
                    Assert.Equal("ab", box.Text);
                    Assert.Equal("ab", box.Current.Value);
                    Assert.Equal("abにほん", box.TextLabel!.Text);
                    Assert.Equal(1f, box.ImeUnderline!.Alpha);
                    Assert.Equal(1f, box.ImeSelectionHighlight!.Alpha);
                    Assert.True(box.TextInputAreaUpdates[^1].CursorOffset > cursorBeforeMove);

                    // Update pre-edit to "日本" with sub-selection collapsed at end (2, 0).
                    host.InjectTextEditing("日本", start: 2, length: 0);
                    break;

                case 5:
                    Assert.Equal("ab日本", box.TextLabel!.Text);
                    Assert.Equal(0f, box.ImeSelectionHighlight!.Alpha);
                    Assert.Equal("ab", box.Current.Value);

                    // Escape cancels IME composition WITHOUT releasing focus.
                    host.InjectKeyDown(Key.Escape);
                    host.InjectKeyUp(Key.Escape);
                    break;

                case 6:
                    Assert.False(box.HasImeComposition);
                    Assert.True(box.HasFocus);
                    Assert.Equal("ab", box.Text);
                    Assert.Equal("ab", box.TextLabel!.Text);
                    Assert.Equal(0f, box.ImeUnderline!.Alpha);

                    // Start another composition and cancel via empty TextEditingEvent.
                    host.InjectTextEditing("か", start: 0, length: 1);
                    break;

                case 7:
                    Assert.True(box.HasImeComposition);
                    host.InjectTextEditing(string.Empty);
                    break;

                case 8:
                    Assert.False(box.HasImeComposition);
                    Assert.Equal("ab", box.Text);

                    // Start composition replacing selection [0..1] ("a"), then commit via TextInputEvent.
                    box.MoveCaretTo(0);
                    box.MoveCaretTo(1, extendSelection: true);
                    host.InjectTextEditing("あ", start: 0, length: 1);
                    break;

                case 9:
                    Assert.True(box.HasImeComposition);
                    Assert.Equal("あb", box.TextLabel!.Text);
                    host.InjectTextInput("亜");
                    break;

                case 10:
                    Assert.False(box.HasImeComposition);
                    Assert.Equal("亜b", box.Text);
                    Assert.Equal("亜b", box.Current.Value);
                    Assert.Equal(1, box.CaretIndex);

                    // Start composition then lose focus -> cancels pre-edit and clears TextInputArea.
                    host.InjectTextEditing("test", start: 0, length: 4);
                    break;

                case 11:
                    Assert.True(box.HasImeComposition);
                    host.InjectMouseMove(new Vector2(400f, 400f));
                    host.InjectMouseDown(MouseButton.Left, new Vector2(400f, 400f));
                    host.InjectMouseUp(MouseButton.Left, new Vector2(400f, 400f));
                    break;

                case 12:
                    Assert.False(box.HasFocus);
                    Assert.False(box.HasImeComposition);
                    Assert.Equal("亜b", box.Text);
                    Assert.Null(box.TextInputAreaUpdates[^1].Area);
                    Verified = true;
                    break;
            }
        }
    }
}
