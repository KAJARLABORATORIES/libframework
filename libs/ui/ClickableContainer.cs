using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A <see cref="Container"/> that responds to pointer clicks and keyboard activation (<see cref="Key.Enter"/>
/// or <see cref="Key.Space"/>) while gated by an <see cref="Enabled"/> bindable.
/// </summary>
public class ClickableContainer : Container
{
    private readonly Action<ValueChangedEvent<bool>> onEnabledChangedAction;

    private bool isMousePressed;
    private bool isKeyPressed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClickableContainer"/> class.
    /// </summary>
    public ClickableContainer()
    {
        onEnabledChangedAction = onEnabledChanged;
        Enabled.BindValueChanged(onEnabledChangedAction);
    }

    /// <summary>
    /// Gets the bindable controlling whether this container can be focused and activated.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public BindableBool Enabled { get; } = new(true);

    /// <summary>
    /// Gets or sets the callback invoked when this container is activated while <see cref="Enabled"/> is <see langword="true"/>.
    /// </summary>
    public Action? Action { get; set; }

    /// <summary>
    /// Gets a value indicating whether this container is currently held down by pointer or keyboard activation.
    /// </summary>
    public bool IsPressed => isMousePressed || isKeyPressed;

    /// <inheritdoc />
    public override bool AcceptsFocus => Enabled.Value;

    /// <inheritdoc />
    public override bool HandlePositionalInput => true;

    /// <summary>
    /// Programmatically triggers activation if <see cref="Enabled"/> is <see langword="true"/>.
    /// </summary>
    /// <returns><see langword="true"/> if activation occurred; otherwise <see langword="false"/>.</returns>
    public bool TriggerClick()
    {
        if (!Enabled.Value)
            return false;

        OnActivated();
        return true;
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();
        UpdateVisualState();
    }

    /// <summary>
    /// Invoked when this container is activated by pointer click, keyboard (<see cref="Key.Enter"/>/<see cref="Key.Space"/>),
    /// or <see cref="TriggerClick"/>.
    /// </summary>
    protected virtual void OnActivated()
        => Action?.Invoke();

    /// <summary>
    /// Invoked when <see cref="Enabled"/> changes value.
    /// </summary>
    protected virtual void OnEnabledChanged(bool enabled)
    {
    }

    /// <summary>
    /// Updates visual state in response to hover, press, focus, or <see cref="Enabled"/> transitions.
    /// </summary>
    protected virtual void UpdateVisualState()
    {
    }

    /// <inheritdoc />
    protected override bool OnHover(HoverEvent e)
    {
        UpdateVisualState();
        return true;
    }

    /// <inheritdoc />
    protected override void OnHoverLost(HoverLostEvent e)
    {
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (Enabled.Value)
        {
            isMousePressed = true;
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (isMousePressed)
        {
            isMousePressed = false;
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnClick(ClickEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        TriggerClick();
        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (!HasFocus || !Enabled.Value)
            return false;

        if (!isActivationKey(e.Key))
            return false;

        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != KeyModifiers.None)
            return false;

        if (!e.Repeat)
        {
            isKeyPressed = true;
            UpdateVisualState();
            TriggerClick();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyUp(KeyUpEvent e)
    {
        if (!isActivationKey(e.Key) || !isKeyPressed)
            return false;

        isKeyPressed = false;
        UpdateVisualState();
        return true;
    }

    /// <inheritdoc />
    protected override void OnFocus(FocusEvent e)
    {
        base.OnFocus(e);
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void OnFocusLost(FocusLostEvent e)
    {
        base.OnFocusLost(e);
        isKeyPressed = false;
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            Enabled.ValueChanged -= onEnabledChangedAction;
            Enabled.UnbindAll();
            Action = null;
            isMousePressed = false;
            isKeyPressed = false;
        }

        base.Dispose(disposing);
    }

    private void onEnabledChanged(ValueChangedEvent<bool> change)
    {
        if (!change.NewValue)
        {
            isMousePressed = false;
            isKeyPressed = false;
        }

        OnEnabledChanged(change.NewValue);
        UpdateVisualState();
    }

    private static bool isActivationKey(Key key)
        => key is Key.Enter or Key.KeypadEnter or Key.Space;
}
