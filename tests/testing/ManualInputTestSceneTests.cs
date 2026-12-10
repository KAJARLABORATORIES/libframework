using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Tests;

[Collection("SDL")]
public sealed partial class ManualInputTestSceneTests
{
    [Fact]
    public void ManualInputTestSceneDrivesClickHoverDragScrollKeyboardImeAndInputManagerDi()
    {
        var result = HeadlessTestSceneRunner.Run<InteractiveManualInputVerificationScene>();

        Assert.True(result.Succeeded);
        Assert.Equal(8, result.PassedSteps);
    }

    [Fact]
    public void UseParentInputDefaultsToFalseAndCanBeToggledForLiveBrowserPassthrough()
    {
        using var scene = new PassthroughToggleScene();
        Assert.False(scene.UseParentInput);
        Assert.False(scene.InputManager.UseParentInput);

        scene.UseParentInput = true;
        Assert.True(scene.UseParentInput);
        Assert.True(scene.InputManager.UseParentInput);
    }

    private sealed partial class PassthroughToggleScene : ManualInputTestScene
    {
    }

    private sealed partial class InteractiveManualInputVerificationScene : ManualInputTestScene
    {
        private readonly ProbeTargetBox targetBox;
        private readonly ProbeTargetBox textReceiver;

        public InteractiveManualInputVerificationScene()
        {
            targetBox = new ProbeTargetBox
            {
                Position = new Vector2(100f, 100f),
                Size = new Vector2(120f, 60f),
                Color = Color4.FromRgba(0x3B82F6FF),
            };

            textReceiver = new ProbeTargetBox
            {
                Position = new Vector2(100f, 200f),
                Size = new Vector2(200f, 40f),
                Color = Color4.FromRgba(0x10B981FF),
            };

            AddStep("add interactive boxes", () => AddRange([targetBox, textReceiver]));

            AddAssert("resolved InputManager matches scene InputManager", () =>
            {
                TestAssert.Same(InputManager, targetBox.ResolvedInputManager);
                TestAssert.Same(InputManager, textReceiver.ResolvedInputManager);
            });

            AddStep("hover and click target", () =>
            {
                MoveMouseTo(targetBox);
                TestAssert.True(targetBox.IsHovered);
                Click(targetBox);
            });

            AddAssert("click observed", () => TestAssert.Equal(1, targetBox.ClickCount));

            AddStep("drag and scroll target", () =>
            {
                var start = targetBox.ScreenSpaceDrawQuad.Center;
                Drag(start, start + new Vector2(30f, 0f));
                Scroll(new Vector2(0f, -2f));
            });

            AddAssert("drag and scroll observed", () =>
            {
                TestAssert.Equal(1, targetBox.DragStartCount);
                TestAssert.True(targetBox.DragCount >= 1);
                TestAssert.Equal(1, targetBox.DragEndCount);
                TestAssert.Equal(new Vector2(0f, -2f), targetBox.LastScrollDelta);
            });

            AddStep("focus text receiver, compose IME, commit text, and tap key", () =>
            {
                Click(textReceiver);
                TestAssert.True(textReceiver.HasFocus);

                EditText("ni", 0, 2);
                EditText(string.Empty, 0, 0);
                TypeText("日本");
                TapKey(Key.Enter);
            });

            AddAssert("keyboard, text, and IME observed", () =>
            {
                TestAssert.Equal(2, textReceiver.EditingEvents.Count);
                TestAssert.Equal("ni", textReceiver.EditingEvents[0]);
                TestAssert.Equal(string.Empty, textReceiver.EditingEvents[1]);
                TestAssert.Equal("日本", textReceiver.ReceivedText);
                TestAssert.Equal(1, textReceiver.KeyDownCount);
                TestAssert.Equal(1, textReceiver.KeyUpCount);
            });
        }
    }

    private sealed partial class ProbeTargetBox : Box
    {
        [Resolved(CanBeNull = true)]
        public InputManager? ResolvedInputManager { get; private set; }

        public int ClickCount { get; private set; }

        public int DragStartCount { get; private set; }

        public int DragCount { get; private set; }

        public int DragEndCount { get; private set; }

        public Vector2 LastScrollDelta { get; private set; }

        public int KeyDownCount { get; private set; }

        public int KeyUpCount { get; private set; }

        public string ReceivedText { get; private set; } = string.Empty;

        public List<string> EditingEvents { get; } = [];

        public override bool AcceptsFocus => true;

        public override bool HandlePositionalInput => true;

        public override bool HandleNonPositionalInput => true;

        protected override bool OnClick(ClickEvent e)
        {
            ClickCount++;
            return true;
        }

        protected override bool OnDragStart(DragStartEvent e)
        {
            DragStartCount++;
            return true;
        }

        protected override bool OnDrag(DragEvent e)
        {
            DragCount++;
            return true;
        }

        protected override void OnDragEnd(DragEndEvent e)
        {
            DragEndCount++;
        }

        protected override bool OnScroll(ScrollEvent e)
        {
            LastScrollDelta = e.ScrollDelta;
            return true;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            KeyDownCount++;
            return true;
        }

        protected override bool OnKeyUp(KeyUpEvent e)
        {
            KeyUpCount++;
            return true;
        }

        protected override bool OnTextInput(TextInputEvent e)
        {
            ReceivedText += e.Text;
            return true;
        }

        protected override bool OnTextEditing(TextEditingEvent e)
        {
            EditingEvents.Add(e.Text);
            return true;
        }
    }
}
