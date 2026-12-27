using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.UI;

/// <summary>
/// Base class for interactive boolean UI controls (such as <see cref="Checkbox"/> and <see cref="ToggleSwitch"/>)
/// backed by <see cref="BindableBool"/> with pointer/keyboard activation, focus outline, and optional text label.
/// </summary>
public abstract class ToggleControl : CompositeDrawable, IHasCurrentValue<bool>
{
    private const float default_label_spacing = 8f;
    private const float default_focus_border_thickness = 2f;

    private readonly Action<ValueChangedEvent<bool>> onValueChangedAction;
    private readonly Action<bool> onDisabledChangedAction;
    private readonly Container indicatorHost;

    private Bindable<bool> current;
    private bool ownsCurrent;

    private Container? defaultFocusIndicator;
    private bool isMousePressed;
    private bool isKeyPressed;
    private bool layoutDirty = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="ToggleControl"/> class.
    /// </summary>
    protected ToggleControl()
    {
        onValueChangedAction = onValueChanged;
        onDisabledChangedAction = onDisabledChanged;

        AutoSizeAxes = Axes.Both;

        current = new BindableBool();
        ownsCurrent = true;
        attachCurrent(current);

        indicatorHost = new Container
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Depth = 0f,
        };
        AddInternal(indicatorHost);
    }

    /// <summary>
    /// Gets or sets the bindable holding the control's boolean value.
    /// </summary>
    public Bindable<bool> Current
    {
        get => current;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (ReferenceEquals(current, value))
                return;

            detachCurrent(current, ownsCurrent);
            current = value;
            ownsCurrent = false;
            attachCurrent(current);
            UpdateVisualState();
        }
    }

    /// <summary>
    /// Gets or sets the current boolean value (convenience passthrough to <see cref="Current"/>).
    /// </summary>
    public bool Value
    {
        get => current.Value;
        set => current.Value = value;
    }

    /// <summary>
    /// Gets or sets the optional text label displayed alongside the toggle indicator.
    /// <see langword="null"/> values are normalized to <see cref="string.Empty"/>.
    /// </summary>
    public string LabelText
    {
        get => field;
        set
        {
            var normalized = value ?? string.Empty;

            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            Label?.Text = normalized;
            markLayoutDirty();
            UpdateVisualState();
        }
    } = string.Empty;

    /// <summary>
    /// Gets or sets the font used by <see cref="Label"/>.
    /// </summary>
    public FontUsage Font
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            Label?.Font = value;
            markLayoutDirty();
        }
    } = FontUsage.DEFAULT;

    /// <summary>
    /// Gets or sets the horizontal spacing in local units between the indicator and <see cref="Label"/>.
    /// Defaults to <c>8</c>.
    /// </summary>
    public float LabelSpacing
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "LabelSpacing must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            markLayoutDirty();
        }
    } = default_label_spacing;

    /// <summary>
    /// Gets or sets the label text color while enabled.
    /// </summary>
    public Color4 LabelColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0xE6EDF3FF);

    /// <summary>
    /// Gets or sets the label text color while <see cref="Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 DisabledLabelColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x8B949EFF);

    /// <summary>
    /// Gets or sets the focus border color displayed while focused and enabled.
    /// </summary>
    public Color4 FocusColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x58A6FFFF);

    /// <summary>
    /// Gets or sets the focus outline border thickness in local units for the default focus indicator.
    /// Defaults to <c>2</c>.
    /// </summary>
    public float FocusBorderThickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "FocusBorderThickness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            syncDefaultFocusIndicator();
        }
    } = default_focus_border_thickness;

    /// <summary>
    /// Gets a value indicating whether this control is currently held down by pointer or keyboard input.
    /// </summary>
    public bool IsPressed => isMousePressed || isKeyPressed;

    /// <inheritdoc />
    public override bool AcceptsFocus => !current.Disabled;

    /// <inheritdoc />
    public override bool HandlePositionalInput => true;

    /// <summary>
    /// Gets the internal indicator drawable created by <see cref="CreateIndicator"/> once loaded.
    /// </summary>
    protected internal Drawable? Indicator { get; private set; }

    /// <summary>
    /// Gets the internal label <see cref="SpriteText"/> created by <see cref="CreateLabel"/> once loaded.
    /// </summary>
    protected internal SpriteText? Label { get; private set; }

    /// <summary>
    /// Gets the internal focus indicator created by <see cref="CreateFocusIndicator"/> once loaded.
    /// </summary>
    protected internal Drawable? FocusIndicator { get; private set; }

    /// <summary>
    /// Gets the local size of the indicator region used to size the indicator host and align <see cref="Label"/>.
    /// </summary>
    protected abstract Vector2 IndicatorSize { get; }

    /// <summary>
    /// Gets the corner radius applied to the default focus indicator around the indicator region.
    /// </summary>
    protected abstract CornerRadius FocusIndicatorCornerRadius { get; }

    /// <summary>
    /// Toggles <see cref="Value"/> if <see cref="Bindable{T}.Disabled"/> is <see langword="false"/>.
    /// </summary>
    /// <returns><see langword="true"/> if the value was toggled; otherwise <see langword="false"/>.</returns>
    public bool Toggle()
    {
        if (current.Disabled)
            return false;

        current.Value = !current.Value;
        return true;
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        indicatorHost.Size = IndicatorSize;

        Indicator = CreateIndicator();
        Indicator.Depth = 1f;
        indicatorHost.Add(Indicator);

        FocusIndicator = CreateFocusIndicator();
        if (!ReferenceEquals(FocusIndicator, defaultFocusIndicator))
            defaultFocusIndicator = null;

        if (FocusIndicator is not null)
        {
            FocusIndicator.Depth = 0f;
            indicatorHost.Add(FocusIndicator);
        }

        Label = CreateLabel();
        Label.Anchor = Anchor.TopLeft;
        Label.Origin = Anchor.TopLeft;
        Label.Text = LabelText;
        Label.Font = Font;
        Label.Depth = 1f;
        AddInternal(Label);

        syncDefaultFocusIndicator();
        markLayoutDirty();
        syncToggleLayout();
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        if (layoutDirty)
            syncToggleLayout();
    }

    /// <summary>
    /// Creates the visual indicator drawable hosted inside the indicator container.
    /// </summary>
    protected abstract Drawable CreateIndicator();

    /// <summary>
    /// Creates the optional <see cref="SpriteText"/> label displayed next to the indicator.
    /// </summary>
    protected virtual SpriteText CreateLabel()
        => new();

    /// <summary>
    /// Creates the focus outline drawable displayed around the indicator when focused, or <see langword="null"/> to omit it.
    /// </summary>
    protected virtual Drawable? CreateFocusIndicator()
    {
        var indicator = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = FocusIndicatorCornerRadius,
            BorderThickness = FocusBorderThickness,
            BorderColor = Color4.WHITE,
        };
        defaultFocusIndicator = indicator;
        return indicator;
    }

    /// <summary>
    /// Updates colors, label visibility, and focus ring in response to value, hover, press, focus, or disabled changes.
    /// </summary>
    protected virtual void UpdateVisualState()
    {
        var disabled = current.Disabled;

        if (Label is not null)
        {
            Label.Color = disabled ? DisabledLabelColor : LabelColor;
            Label.Alpha = string.IsNullOrEmpty(LabelText) ? 0f : 1f;
        }

        if (FocusIndicator is not null)
        {
            FocusIndicator.Color = FocusColor;
            FocusIndicator.Alpha = HasFocus && !disabled ? 1f : 0f;
        }
    }

    /// <summary>
    /// Marks the indicator/label layout dirty and refreshes the default focus ring geometry.
    /// </summary>
    protected void InvalidateToggleLayout()
    {
        syncDefaultFocusIndicator();
        markLayoutDirty();
    }

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if ((invalidation & (Invalidation.Geometry | Invalidation.Layout)) != Invalidation.None)
            markLayoutDirty();

        if (source == InvalidationSource.Self && (invalidation & Invalidation.DrawNode) != Invalidation.None)
            syncDefaultFocusIndicator();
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

        if (!current.Disabled)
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

        Toggle();
        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (!HasFocus || current.Disabled)
            return false;

        if (e.Key is not (Key.Enter or Key.KeypadEnter or Key.Space))
            return false;

        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != KeyModifiers.None)
            return false;

        if (!e.Repeat)
        {
            isKeyPressed = true;
            Toggle();
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyUp(KeyUpEvent e)
    {
        if (e.Key is not (Key.Enter or Key.KeypadEnter or Key.Space) || !isKeyPressed)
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
            detachCurrent(current, ownsCurrent);
            isMousePressed = false;
            isKeyPressed = false;
        }

        base.Dispose(disposing);
    }

    private void attachCurrent(Bindable<bool> bindable)
    {
        bindable.ValueChanged += onValueChangedAction;
        bindable.DisabledChanged += onDisabledChangedAction;
    }

    private void detachCurrent(Bindable<bool> bindable, bool unbindOwned)
    {
        bindable.ValueChanged -= onValueChangedAction;
        bindable.DisabledChanged -= onDisabledChangedAction;

        if (unbindOwned)
            bindable.UnbindBindings();
    }

    private void onValueChanged(ValueChangedEvent<bool> change)
        => UpdateVisualState();

    private void onDisabledChanged(bool disabled)
    {
        if (disabled)
        {
            isMousePressed = false;
            isKeyPressed = false;
        }

        UpdateVisualState();
    }

    private void markLayoutDirty()
        => layoutDirty = true;

    private void syncDefaultFocusIndicator()
    {
        if (defaultFocusIndicator is null)
            return;

        defaultFocusIndicator.CornerRadius = FocusIndicatorCornerRadius;
        defaultFocusIndicator.BorderThickness = FocusBorderThickness;
        defaultFocusIndicator.MaskingSmoothness = MaskingSmoothness;
    }

    private void syncToggleLayout()
    {
        layoutDirty = false;

        var indicatorSize = IndicatorSize;
        indicatorHost.Size = indicatorSize;

        if (Label is null || string.IsNullOrEmpty(LabelText))
        {
            indicatorHost.Position = Vector2.Zero;
            return;
        }

        var labelHeight = Label.DrawSize.Y;
        var rowHeight = MathF.Max(indicatorSize.Y, labelHeight);

        indicatorHost.Position = new Vector2(0f, MathF.Max(0f, (rowHeight - indicatorSize.Y) * 0.5f));
        Label.Position = new Vector2(indicatorSize.X + LabelSpacing, MathF.Max(0f, (rowHeight - labelHeight) * 0.5f));
    }
}
