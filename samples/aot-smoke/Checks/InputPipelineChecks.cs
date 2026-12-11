using System.Numerics;
using System.Runtime.CompilerServices;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class InputPipelineChecks
{
    public static void Run()
    {
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<KeyboardState>()
                || RuntimeHelpers.IsReferenceOrContainsReferences<MouseState>()
                || RuntimeHelpers.IsReferenceOrContainsReferences<InputState>())
            {
                throw new InvalidOperationException("InputState snapshots must remain unmanaged-compatible value types under NativeAOT.");
            }

            var kb = KeyboardState.EMPTY.WithKeyDown(Key.ShiftLeft).WithKeyDown(Key.A);
            var mouse = MouseState.EMPTY
                .WithPosition(new Vector2(20f, 30f))
                .WithPosition(new Vector2(25f, 40f))
                .WithButtonDown(MouseButton.Left)
                .WithScrollDelta(new Vector2(0f, 1f));
            var inputState = new InputState(kb, mouse, windowHasFocus: true);

            using var target = new Drawable
            {
                Position = new Vector2(10f, 10f),
                Size = new Vector2(100f, 100f),
            };

            var click = new ClickEvent(inputState, MouseButton.Left, new Vector2(20f, 30f), target);
            var keyDown = new KeyDownEvent(inputState, Key.A, repeat: false, target);
            var textInput = new TextInputEvent(inputState, "A", target);
            var textEditing = new TextEditingEvent(inputState, "あ", start: 0, length: 1, target: target);
            var focus = new FocusEvent(inputState, previousFocused: null, target: target);

            if (!Key.ShiftLeft.IsModifier
                || KeyModifiers.FromKey(Key.ShiftLeft) != KeyModifiers.Shift
                || !inputState.Modifiers.HasShift
                || !kb.IsKeyDown(Key.A)
                || !mouse.IsButtonJustPressed(MouseButton.Left)
                || click.MouseDownPosition != new Vector2(10f, 20f)
                || keyDown.Key != Key.A
                || textInput.Text != "A"
                || textEditing.Text != "あ"
                || textEditing.Length != 1
                || !ReferenceEquals(focus.Target, target))
            {
                throw new InvalidOperationException("Input primitives and UIEvent check failed under NativeAOT.");
            }

            using var maskedRoot = new Container
            {
                Size = new Vector2(50f, 50f),
                Masking = true,
            };
            using var inputChild = new SmokeInputDrawable
            {
                Size = new Vector2(100f, 50f),
            };
            maskedRoot.Add(inputChild);

            var posQueue = new List<Drawable>();
            maskedRoot.BuildPositionalInputQueue(new Vector2(25f, 25f), posQueue);
            var clippedQueue = new List<Drawable>();
            maskedRoot.BuildPositionalInputQueue(new Vector2(75f, 25f), clippedQueue);
            var nonPosQueue = new List<Drawable>();
            maskedRoot.BuildNonPositionalInputQueue(nonPosQueue);

            if (posQueue.Count != 1
                || !ReferenceEquals(posQueue[0], inputChild)
                || clippedQueue.Count != 0
                || nonPosQueue.Count != 1
                || !ReferenceEquals(nonPosQueue[0], inputChild))
            {
                throw new InvalidOperationException("Drawable input traversal and masking check failed under NativeAOT.");
            }

            using var manualInput = new ManualInputManager { Size = new Vector2(200f, 200f) };
            using var passThrough = new PassThroughInputManager { Size = new Vector2(200f, 200f) };
            using var smokeButton = new SmokeInteractiveControl { Size = new Vector2(80f, 80f) };
            passThrough.Add(smokeButton);
            manualInput.Add(passThrough);

            manualInput.SetWindowFocus(true);
            manualInput.Click(MouseButton.Left, new Vector2(40f, 40f));
            manualInput.PressKey(Key.Enter);
            manualInput.EditText("ni", 0, 2);
            manualInput.EditText(string.Empty);
            manualInput.InputText("ok");

            if (!smokeButton.IsHovered
                || !smokeButton.HasFocus
                || smokeButton.Clicks != 1
                || smokeButton.Keys != 1
                || smokeButton.TextEdits != 2
                || smokeButton.TextInputs != 1)
            {
                throw new InvalidOperationException("ManualInputManager / PassThroughInputManager check failed under NativeAOT.");
            }

            using var bindingManual = new ManualInputManager { Size = new Vector2(200f, 200f) };
            using var bindingContainer = new KeyBindingContainer<SmokeBindingAction>(SimultaneousBindingMode.All)
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                KeyBindings =
                [
                    new(new KeyCombination(InputKey.Control, Key.S), SmokeBindingAction.Save),
                ],
            };
            using var bindingHandler = new SmokeBindingHandler();
            bindingContainer.Add(bindingHandler);
            bindingManual.Add(bindingContainer);

            bindingManual.PressKey(Key.ControlLeft);
            bindingManual.PressKey(Key.S);
            bindingManual.ReleaseKey(Key.S);
            bindingManual.ReleaseKey(Key.ControlLeft);

            if (bindingHandler.PressedCount != 1 || bindingHandler.ReleasedCount != 1)
                throw new InvalidOperationException("KeyBindingContainer<TAction> check failed under NativeAOT.");
        }

        using (var phase5Host = new HeadlessGameHost())
        {
            using var phase5Game = new Phase5InputSmokeGame(phase5Host);
            phase5Host.RunFrames(phase5Game, 7);

            if (!ReferenceEquals(phase5Game.InputManager, phase5Game.ResolvedInputManager)
                || !ReferenceEquals(phase5Game.InputManager, phase5Game.RotatedTarget.ResolvedInputManager)
                || phase5Game.RotatedTarget.Clicks != 1
                || phase5Game.ClippedOverflowTarget.Clicks != 0
                || phase5Game.DragTarget.DragStarts != 1
                || phase5Game.DragTarget.DragEnds != 1
                || phase5Game.DragTarget.Scrolls != 1
                || phase5Game.PassThroughTarget.Clicks != 1
                || phase5Game.RotatedTarget.FocusLosses != 1
                || !phase5Game.TextTarget.HasFocus
                || phase5Game.TextTarget.ReceivedText != "aot"
                || phase5Game.TextTarget.TextEditCount != 2
                || !ReferenceEquals(phase5Game.Clipboard, phase5Game.ResolvedClipboard)
                || !ReferenceEquals(phase5Game.Clipboard, phase5Game.TextTarget.ResolvedClipboard)
                || phase5Game.Clipboard.GetText() != "aot-clip"
                || phase5Game.ActionHandler.ResetPressed != 1
                || phase5Game.ActionHandler.ResetReleased != 1
                || phase5Game.ActionHandler.TabPressed != 1
                || phase5Game.ActionHandler.TabReleased != 1
                || phase5Game.ActionHandler.ZoomPressed != 1
                || phase5Game.ActionHandler.ZoomReleased != 1)
            {
                throw new InvalidOperationException("Phase 5 end-to-end HeadlessGameHost input pipeline check failed under NativeAOT.");
            }
        }
    }
}

internal sealed class SmokeInputDrawable : Drawable
{
    public override bool AcceptsFocus => true;

    public override bool HandleNonPositionalInput => true;
}

internal sealed class SmokeInteractiveControl : Drawable
{
    public int Clicks { get; private set; }

    public int Keys { get; private set; }

    public int TextInputs { get; private set; }

    public int TextEdits { get; private set; }

    public override bool AcceptsFocus => true;

    protected override bool OnHover(HoverEvent e) => true;

    protected override bool OnMouseDown(MouseDownEvent e) => true;

    protected override bool OnClick(ClickEvent e)
    {
        Clicks++;
        return true;
    }

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        Keys++;
        return true;
    }

    protected override bool OnTextInput(TextInputEvent e)
    {
        TextInputs++;
        return true;
    }

    protected override bool OnTextEditing(TextEditingEvent e)
    {
        TextEdits++;
        return true;
    }
}

internal enum SmokeBindingAction
{
    Save,
}

internal sealed class SmokeBindingHandler : Drawable, IKeyBindingHandler<SmokeBindingAction>
{
    public int PressedCount { get; private set; }

    public int ReleasedCount { get; private set; }

    public bool OnPressed(KeyBindingPressEvent<SmokeBindingAction> e)
    {
        if (e.Action == SmokeBindingAction.Save)
        {
            PressedCount++;
            return true;
        }

        return false;
    }

    public void OnReleased(KeyBindingReleaseEvent<SmokeBindingAction> e)
    {
        if (e.Action == SmokeBindingAction.Save)
            ReleasedCount++;
    }
}

internal enum Phase5SmokeAction
{
    Reset,
    CycleFocus,
    ZoomIn,
}

internal sealed partial class Phase5InputSmokeGame : Game
{
    private readonly HeadlessGameHost headlessHost;
    private int frame;

    public Phase5InputSmokeGame(HeadlessGameHost headlessHost)
    {
        this.headlessHost = headlessHost;
    }

    [Resolved]
    public InputManager ResolvedInputManager { get; private set; } = null!;

    [Resolved]
    public IClipboard ResolvedClipboard { get; private set; } = null!;

    public Phase5SmokeControl RotatedTarget { get; } = new()
    {
        Position = new Vector2(10f, 10f),
        Size = new Vector2(60f, 60f),
    };

    public Phase5SmokeControl ClippedOverflowTarget { get; } = new()
    {
        Position = new Vector2(180f, 10f),
        Size = new Vector2(100f, 60f),
    };

    public Phase5SmokeControl DragTarget { get; } = new()
    {
        Position = new Vector2(260f, 40f),
        Size = new Vector2(100f, 80f),
        AllowDrag = true,
    };

    public Phase5SmokeControl TextTarget { get; } = new()
    {
        Position = new Vector2(260f, 150f),
        Size = new Vector2(120f, 60f),
        RequestsTextInputFlag = true,
    };

    public Phase5SmokeControl PassThroughTarget { get; } = new()
    {
        Position = new Vector2(10f, 10f),
        Size = new Vector2(80f, 60f),
    };

    public Phase5ActionHandler ActionHandler { get; } = new()
    {
        RelativeSizeAxes = Axes.Both,
        Size = Vector2.One,
    };

    protected override void Load()
    {
        var bindings = new KeyBindingContainer<Phase5SmokeAction>(SimultaneousBindingMode.All)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            KeyBindings =
            [
                new(new KeyCombination(InputKey.Control, Key.R), Phase5SmokeAction.Reset),
                new(new KeyCombination(Key.Tab), Phase5SmokeAction.CycleFocus),
                new(new KeyCombination(InputKey.Control, InputKey.MouseWheelUp), Phase5SmokeAction.ZoomIn),
            ],
        };

        var maskedPanel = new Container
        {
            Position = new Vector2(20f, 20f),
            Size = new Vector2(200f, 200f),
            Masking = true,
        };

        var rotatedGroup = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(120f, 120f),
            Rotation = 45f,
        };

        rotatedGroup.Add(RotatedTarget);
        maskedPanel.AddRange([rotatedGroup, ClippedOverflowTarget]);

        var passThrough = new PassThroughInputManager
        {
            Position = new Vector2(400f, 40f),
            Size = new Vector2(120f, 100f),
        };

        passThrough.Add(PassThroughTarget);
        bindings.AddRange([maskedPanel, DragTarget, TextTarget, passThrough, ActionHandler]);
        Root.Add(bindings);
    }

    protected override void Update()
    {
        frame++;

        switch (frame)
        {
            case 1:
            {
                var rotatedCenter = RotatedTarget.ToScreenSpace(new Vector2(30f, 30f));
                headlessHost.InjectWindowFocus(true);
                headlessHost.InjectMouseMove(rotatedCenter);
                headlessHost.InjectMouseDown(MouseButton.Left, rotatedCenter);
                headlessHost.InjectMouseUp(MouseButton.Left, rotatedCenter);

                // Clipped overflow region outside maskedPanel (x=250 is past 20+200=220).
                headlessHost.InjectMouseDown(MouseButton.Left, new Vector2(250f, 50f));
                headlessHost.InjectMouseUp(MouseButton.Left, new Vector2(250f, 50f));
                break;
            }

            case 2:
                // Drag & scroll on DragTarget ([260..360, 40..120]).
                headlessHost.InjectMouseScroll(new Vector2(0f, -1f), new Vector2(300f, 80f));
                headlessHost.InjectMouseDown(MouseButton.Left, new Vector2(300f, 80f));
                headlessHost.InjectMouseMove(new Vector2(330f, 80f));
                break;

            case 3:
                headlessHost.InjectMouseMove(new Vector2(360f, 95f));
                headlessHost.InjectMouseUp(MouseButton.Left, new Vector2(360f, 95f));
                break;

            case 4:
                // Click PassThroughTarget inside nested PassThroughInputManager ([410..490, 50..110]).
                headlessHost.InjectMouseMove(new Vector2(440f, 70f));
                headlessHost.InjectMouseDown(MouseButton.Left, new Vector2(440f, 70f));
                headlessHost.InjectMouseUp(MouseButton.Left, new Vector2(440f, 70f));
                break;

            case 5:
                // Switch focus to TextTarget, exercise IME composition, clipboard, text input, and key bindings.
                Clipboard.SetText("aot-clip");
                InputManager.ChangeFocus(TextTarget);
                headlessHost.InjectTextEditing("aot-ime", 0, 3);
                headlessHost.InjectTextEditing(string.Empty);
                headlessHost.InjectTextInput("aot");
                headlessHost.InjectKeyDown(Key.Tab);
                headlessHost.InjectKeyUp(Key.Tab);
                headlessHost.InjectKeyDown(Key.ControlLeft, KeyModifiers.Control);
                headlessHost.InjectKeyDown(Key.R, KeyModifiers.Control);
                headlessHost.InjectMouseScroll(new Vector2(0f, 1f), new Vector2(300f, 180f));
                headlessHost.InjectKeyUp(Key.R, KeyModifiers.Control);
                headlessHost.InjectKeyUp(Key.ControlLeft);
                break;
        }
    }
}

internal sealed partial class Phase5SmokeControl : Drawable
{
    [Resolved]
    public InputManager ResolvedInputManager { get; private set; } = null!;

    [Resolved]
    public IClipboard ResolvedClipboard { get; private set; } = null!;

    public bool AllowDrag { get; init; }

    public bool RequestsTextInputFlag { get; init; }

    public int Clicks { get; private set; }

    public int DragStarts { get; private set; }

    public int DragEnds { get; private set; }

    public int Scrolls { get; private set; }

    public int FocusLosses { get; private set; }

    public string ReceivedText { get; private set; } = string.Empty;

    public int TextEditCount { get; private set; }

    public override bool AcceptsFocus => true;

    public override bool RequestsTextInput => RequestsTextInputFlag;

    protected override bool OnHover(HoverEvent e) => true;

    protected override bool OnMouseDown(MouseDownEvent e) => e.Button == MouseButton.Left;

    protected override bool OnClick(ClickEvent e)
    {
        Clicks++;
        return true;
    }

    protected override bool OnDragStart(DragStartEvent e)
    {
        if (!AllowDrag || e.Button != MouseButton.Left)
            return false;

        DragStarts++;
        return true;
    }

    protected override bool OnDrag(DragEvent e) => AllowDrag;

    protected override void OnDragEnd(DragEndEvent e) => DragEnds++;

    protected override bool OnScroll(ScrollEvent e)
    {
        if (e.CurrentState.Modifiers.HasControl)
            return false;

        Scrolls++;
        return true;
    }

    protected override void OnFocusLost(FocusLostEvent e) => FocusLosses++;

    protected override bool OnTextInput(TextInputEvent e)
    {
        ReceivedText += e.Text;
        return true;
    }

    protected override bool OnTextEditing(TextEditingEvent e)
    {
        TextEditCount++;
        return true;
    }
}

internal sealed class Phase5ActionHandler : Drawable, IKeyBindingHandler<Phase5SmokeAction>
{
    public int ResetPressed { get; private set; }

    public int ResetReleased { get; private set; }

    public int TabPressed { get; private set; }

    public int TabReleased { get; private set; }

    public int ZoomPressed { get; private set; }

    public int ZoomReleased { get; private set; }

    public bool OnPressed(KeyBindingPressEvent<Phase5SmokeAction> e)
    {
        switch (e.Action)
        {
            case Phase5SmokeAction.Reset:
                ResetPressed++;
                return true;

            case Phase5SmokeAction.CycleFocus:
                TabPressed++;
                return true;

            case Phase5SmokeAction.ZoomIn:
                ZoomPressed++;
                return true;

            default:
                return false;
        }
    }

    public void OnReleased(KeyBindingReleaseEvent<Phase5SmokeAction> e)
    {
        switch (e.Action)
        {
            case Phase5SmokeAction.Reset:
                ResetReleased++;
                break;

            case Phase5SmokeAction.CycleFocus:
                TabReleased++;
                break;

            case Phase5SmokeAction.ZoomIn:
                ZoomReleased++;
                break;
        }
    }
}
