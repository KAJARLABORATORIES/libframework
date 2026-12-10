using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// A <see cref="TestScene"/> whose content is hosted inside a <see cref="ManualInputManager"/>,
/// enabling deterministic synthetic mouse, keyboard, focus, and IME input steps in headless runs
/// as well as optional live-input passthrough in interactive test browsers.
/// </summary>
public abstract partial class ManualInputTestScene : TestScene
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ManualInputTestScene"/> class.
    /// </summary>
    protected ManualInputTestScene()
    {
        InputManager = new ManualInputManager
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var sceneContent = base.Content;
        RemoveInternal(sceneContent, disposeImmediately: false);
        InputManager.Add(sceneContent);
        AddInternal(InputManager);
    }

    /// <summary>
    /// Gets the <see cref="ManualInputManager"/> isolating input for this scene's content.
    /// </summary>
    [Cached(typeof(InputManager))]
    public ManualInputManager InputManager { get; }

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="InputManager"/> forwards real input events
    /// from an ancestor <see cref="Input.InputManager"/> (for example, live interaction inside a test browser).
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseParentInput
    {
        get => InputManager.UseParentInput;
        set => InputManager.UseParentInput = value;
    }

    /// <summary>
    /// Synchronously moves the synthetic pointer to <paramref name="screenSpacePosition"/>.
    /// </summary>
    public void MoveMouseTo(Vector2 screenSpacePosition)
        => InputManager.MoveMouseTo(screenSpacePosition);

    /// <summary>
    /// Synchronously moves the synthetic pointer to the screen-space center of <paramref name="target"/>.
    /// </summary>
    public void MoveMouseTo(Drawable target)
    {
        ArgumentNullException.ThrowIfNull(target);
        InputManager.MoveMouseTo(target.ScreenSpaceDrawQuad.Center);
    }

    /// <summary>
    /// Synchronously presses <paramref name="button"/> at the current pointer position.
    /// </summary>
    public void PressButton(MouseButton button = MouseButton.Left)
        => InputManager.PressButton(button);

    /// <summary>
    /// Synchronously releases <paramref name="button"/> at the current pointer position.
    /// </summary>
    public void ReleaseButton(MouseButton button = MouseButton.Left)
        => InputManager.ReleaseButton(button);

    /// <summary>
    /// Synchronously clicks <paramref name="button"/>, optionally moving to <paramref name="screenSpacePosition"/> first.
    /// </summary>
    public void Click(MouseButton button = MouseButton.Left, Vector2? screenSpacePosition = null)
        => InputManager.Click(button, screenSpacePosition);

    /// <summary>
    /// Synchronously moves to the screen-space center of <paramref name="target"/> and clicks <paramref name="button"/>.
    /// </summary>
    public void Click(Drawable target, MouseButton button = MouseButton.Left)
    {
        ArgumentNullException.ThrowIfNull(target);
        InputManager.Click(button, target.ScreenSpaceDrawQuad.Center);
    }

    /// <summary>
    /// Synchronously performs a press-move-release drag gesture from <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    public void Drag(Vector2 from, Vector2 to, MouseButton button = MouseButton.Left)
    {
        InputManager.MoveMouseTo(from);
        InputManager.PressButton(button);

        var delta = to - from;
        var distance = delta.Length();
        var threshold = InputManager.DragDistanceThreshold;

        if (threshold > 0f && distance > threshold)
            InputManager.MoveMouseTo(from + (delta / distance * threshold));
        else if (threshold <= 0f && distance > 0f)
            InputManager.MoveMouseTo(Vector2.Lerp(from, to, 0.5f));

        InputManager.MoveMouseTo(to);
        InputManager.ReleaseButton(button);
    }

    /// <summary>
    /// Synchronously dispatches a scroll wheel event at the current pointer position.
    /// </summary>
    public void Scroll(Vector2 scrollDelta, bool isPrecise = false)
        => InputManager.Scroll(scrollDelta, isPrecise);

    /// <summary>
    /// Synchronously presses <paramref name="key"/> with optional <paramref name="modifiers"/> and <paramref name="repeat"/> state.
    /// </summary>
    public void PressKey(Key key, KeyModifiers modifiers = KeyModifiers.None, bool repeat = false)
        => InputManager.PressKey(key, modifiers, repeat);

    /// <summary>
    /// Synchronously releases <paramref name="key"/>.
    /// </summary>
    public void ReleaseKey(Key key, KeyModifiers modifiers = KeyModifiers.None)
        => InputManager.ReleaseKey(key, modifiers);

    /// <summary>
    /// Synchronously presses and immediately releases <paramref name="key"/>.
    /// </summary>
    public void TapKey(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        InputManager.PressKey(key, modifiers);
        InputManager.ReleaseKey(key, modifiers);
    }

    /// <summary>
    /// Synchronously delivers committed UTF-8 <paramref name="text"/> input.
    /// </summary>
    public void TypeText(string text)
        => InputManager.InputText(text);

    /// <summary>
    /// Synchronously delivers an IME composition event (pass an empty <paramref name="text"/> to cancel composition).
    /// </summary>
    public void EditText(string text, int start = 0, int length = 0)
        => InputManager.EditText(text, start, length);

    /// <summary>
    /// Synchronously updates window focus state inside this scene's <see cref="InputManager"/>.
    /// </summary>
    public void SetWindowFocus(bool hasFocus)
        => InputManager.SetWindowFocus(hasFocus);

    /// <inheritdoc />
    protected override void LoadComplete()
    {
        InputManager.SetWindowFocus(true);
        base.LoadComplete();
    }
}
