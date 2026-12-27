using System.Numerics;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A reactive numeric slider control backed by <see cref="BindableNumber{T}"/> supporting
/// pointer click-to-seek, drag scrubbing, mouse-wheel stepping, keyboard navigation,
/// horizontal and vertical orientations, and customizable visual chrome.
/// </summary>
/// <typeparam name="T">The numeric value type controlled by the slider.</typeparam>
public class SliderBar<T> : CompositeDrawable, IHasCurrentValue<T>
    where T : struct, INumber<T>, IMinMaxValue<T>
{
    private const float default_length = 220f;
    private const float default_cross_size = 28f;
    private const float default_track_thickness = 6f;
    private const float default_thumb_size = 16f;
    private const float default_focus_border_thickness = 2f;
    private const float default_focus_corner_radius = 6f;

    private readonly Action<ValueChangedEvent<T>> onValueChangedAction;
    private readonly Action<bool> onDisabledChangedAction;
    private readonly Action<T> onRangeChangedAction;

    private BindableNumber<T> currentNumber;
    private bool ownsCurrentNumber;

    private Container? defaultFocusIndicator;

    private bool isPointerDown;
    private bool visualLayoutDirty = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="SliderBar{T}"/> class.
    /// </summary>
    /// <param name="direction">The axis along which the slider operates.</param>
    public SliderBar(Direction direction = Direction.Horizontal)
    {
        if (direction is not (Direction.Horizontal or Direction.Vertical))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unsupported slider direction.");

        onValueChangedAction = onValueChanged;
        onDisabledChangedAction = onDisabledChanged;
        onRangeChangedAction = onRangeChanged;

        currentNumber = new BindableNumber<T>(T.Zero)
        {
            MinValue = T.Zero,
            MaxValue = T.One,
        };
        ownsCurrentNumber = true;
        attachCurrentNumber(currentNumber);

        Direction = direction;
        Size = direction == Direction.Horizontal
            ? new Vector2(default_length, default_cross_size)
            : new Vector2(default_cross_size, default_length);
    }

    /// <summary>
    /// Gets or sets the bindable holding the slider's current value.
    /// Assigning a <see cref="BindableNumber{T}"/> attaches directly; assigning another <see cref="Bindable{T}"/>
    /// binds an internal <see cref="BindableNumber{T}"/> to it.
    /// </summary>
    public Bindable<T> Current
    {
        get => currentNumber;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (ReferenceEquals(currentNumber, value))
                return;

            detachCurrentNumber(currentNumber, ownsCurrentNumber);

            if (value is BindableNumber<T> number)
            {
                currentNumber = number;
                ownsCurrentNumber = false;
            }
            else
            {
                var wrapper = new BindableNumber<T>(value.Value)
                {
                    MinValue = T.Zero,
                    MaxValue = T.One,
                };
                wrapper.BindTo(value);
                currentNumber = wrapper;
                ownsCurrentNumber = true;
            }

            attachCurrentNumber(currentNumber);
            markLayoutDirty();
            UpdateVisualState();
        }
    }

    /// <summary>
    /// Gets or sets the typed <see cref="BindableNumber{T}"/> backing this slider.
    /// </summary>
    public BindableNumber<T> CurrentNumber
    {
        get => currentNumber;
        set => Current = value;
    }

    /// <summary>
    /// Gets or sets the current numeric value (convenience passthrough to <see cref="Current"/>).
    /// </summary>
    public T Value
    {
        get => currentNumber.Value;
        set => currentNumber.Value = value;
    }

    /// <summary>
    /// Gets or sets the orientation axis of this slider (<see cref="Direction.Horizontal"/> or <see cref="Direction.Vertical"/>).
    /// </summary>
    public Direction Direction
    {
        get => field;
        set
        {
            if (value is not (Direction.Horizontal or Direction.Vertical))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported slider direction.");

            if (field == value)
                return;

            field = value;
            isPointerDown = false;
            IsDragging = false;
            markLayoutDirty();
            UpdateVisualState();
        }
    }

    /// <summary>
    /// Gets or sets the step size applied per keyboard arrow or mouse-wheel increment.
    /// When <see cref="INumberBase{TSelf}.Zero"/> (default), uses <see cref="BindableNumber{T}.Precision"/> if positive,
    /// otherwise 5% of the active range (or <c>1</c> for integer types).
    /// </summary>
    public T KeyboardStep
    {
        get => field;
        set
        {
            if (T.IsNaN(value) || value < T.Zero)
                throw new ArgumentOutOfRangeException(nameof(value), value, "KeyboardStep must be finite and non-negative.");

            field = value;
        }
    } = T.Zero;

    /// <summary>
    /// Gets or sets the multiplier applied to <see cref="KeyboardStep"/> on <see cref="Key.PageUp"/> and <see cref="Key.PageDown"/>.
    /// Defaults to <c>5</c>.
    /// </summary>
    public int PageStepMultiplier
    {
        get => field;
        set
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "PageStepMultiplier must be positive.");

            field = value;
        }
    } = 5;

    /// <summary>
    /// Gets or sets a value indicating whether scrolling the mouse wheel while hovered steps the slider value.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool EnableWheelStepping { get; set; } = true;

    /// <summary>
    /// Gets or sets the cross-axis thickness of the slider track and fill bar in local units.
    /// Defaults to <c>6</c>.
    /// </summary>
    public float TrackThickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "TrackThickness must be finite and positive.");

            if (field.Equals(value))
                return;

            field = value;
            markLayoutDirty();
        }
    } = default_track_thickness;

    /// <summary>
    /// Gets or sets the diameter of the slider thumb handle in local units.
    /// Defaults to <c>16</c>.
    /// </summary>
    public float ThumbSize
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "ThumbSize must be finite and positive.");

            if (field.Equals(value))
                return;

            field = value;
            markLayoutDirty();
        }
    } = default_thumb_size;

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
    /// Gets or sets the background track color.
    /// </summary>
    public Color4 TrackColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x30363DFF);

    /// <summary>
    /// Gets or sets the active filled track color.
    /// </summary>
    public Color4 FillColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x1F6FEBFF);

    /// <summary>
    /// Gets or sets the filled track color when <see cref="Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 DisabledFillColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x484F58FF);

    /// <summary>
    /// Gets or sets the thumb color in the resting enabled state.
    /// </summary>
    public Color4 ThumbColor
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
    /// Gets or sets the thumb color while hovered.
    /// </summary>
    public Color4 ThumbHoverColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.WHITE;

    /// <summary>
    /// Gets or sets the thumb color while actively dragged or pressed.
    /// </summary>
    public Color4 ThumbDragColor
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
    /// Gets or sets the thumb color when <see cref="Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 DisabledThumbColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x6E7681FF);

    /// <summary>
    /// Gets or sets the focus outline color shown while focused and enabled.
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
    /// Gets a value indicating whether the user is currently dragging the slider handle.
    /// </summary>
    public bool IsDragging { get; private set; }

    /// <summary>
    /// Gets the normalized position of <see cref="Value"/> within [<see cref="BindableNumber{T}.MinValue"/>, <see cref="BindableNumber{T}.MaxValue"/>] in <c>[0, 1]</c>.
    /// </summary>
    public double NormalizedValue => computeNormalizedValue();

    /// <inheritdoc />
    public override bool AcceptsFocus => !currentNumber.Disabled;

    /// <inheritdoc />
    public override bool HandlePositionalInput => true;

    /// <summary>
    /// Gets the internal track drawable created by <see cref="CreateTrack"/> once loaded.
    /// </summary>
    protected internal Drawable? Track { get; private set; }

    /// <summary>
    /// Gets the internal active fill drawable created by <see cref="CreateFill"/> once loaded.
    /// </summary>
    protected internal Drawable? Fill { get; private set; }

    /// <summary>
    /// Gets the internal thumb drawable created by <see cref="CreateThumb"/> once loaded.
    /// </summary>
    protected internal Drawable? Thumb { get; private set; }

    /// <summary>
    /// Gets the internal focus indicator created by <see cref="CreateFocusIndicator"/> once loaded.
    /// </summary>
    protected internal Drawable? FocusIndicator { get; private set; }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        Track = CreateTrack();
        Track.Depth = 3f;
        AddInternal(Track);

        Fill = CreateFill();
        Fill.Depth = 2f;
        AddInternal(Fill);

        Thumb = CreateThumb();
        Thumb.Depth = 1f;
        AddInternal(Thumb);

        FocusIndicator = CreateFocusIndicator();
        if (!ReferenceEquals(FocusIndicator, defaultFocusIndicator))
            defaultFocusIndicator = null;

        if (FocusIndicator is not null)
        {
            FocusIndicator.Depth = 0f;
            AddInternal(FocusIndicator);
        }

        syncDefaultFocusIndicator();
        markLayoutDirty();
        syncVisualLayout();
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        if (visualLayoutDirty)
            syncVisualLayout();
    }

    /// <summary>
    /// Creates the background track drawable for this slider.
    /// </summary>
    protected virtual Drawable CreateTrack()
        => new RoundedBox
        {
            CornerRadius = float.MaxValue,
        };

    /// <summary>
    /// Creates the active fill bar drawable for this slider.
    /// </summary>
    protected virtual Drawable CreateFill()
        => new RoundedBox
        {
            CornerRadius = float.MaxValue,
        };

    /// <summary>
    /// Creates the draggable thumb handle drawable for this slider.
    /// </summary>
    protected virtual Drawable CreateThumb()
        => new RoundedBox
        {
            CornerRadius = float.MaxValue,
            BorderThickness = 1.5f,
            BorderColor = Color4.FromRgba(0x0D1117CC),
        };

    /// <summary>
    /// Creates the focus outline drawable shown while focused, or <see langword="null"/> to omit it.
    /// </summary>
    protected virtual Drawable? CreateFocusIndicator()
    {
        var indicator = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = CornerRadius.HasRounding ? CornerRadius : new CornerRadius(default_focus_corner_radius),
            BorderThickness = FocusBorderThickness,
            BorderColor = Color4.WHITE,
        };
        defaultFocusIndicator = indicator;
        return indicator;
    }

    /// <summary>
    /// Updates colors and focus indicator state in response to value, hover, drag, focus, or disabled changes.
    /// </summary>
    protected virtual void UpdateVisualState()
    {
        var disabled = currentNumber.Disabled;

        Track?.Color = TrackColor;
        Fill?.Color = disabled ? DisabledFillColor : FillColor;
        Thumb?.Color = disabled
            ? DisabledThumbColor
            : IsDragging || isPointerDown
                ? ThumbDragColor
                : IsHovered
                    ? ThumbHoverColor
                    : ThumbColor;

        if (FocusIndicator is not null)
        {
            FocusIndicator.Color = FocusColor;
            FocusIndicator.Alpha = HasFocus && !disabled ? 1f : 0f;
        }
    }

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if ((invalidation & (Invalidation.Geometry | Invalidation.Layout | Invalidation.DrawInfo)) != Invalidation.None)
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

        if (!currentNumber.Disabled)
        {
            isPointerDown = true;
            setValueFromLocalPosition(e.MousePosition);
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnMouseMove(MouseMoveEvent e)
    {
        if (!isPointerDown || IsDragging || currentNumber.Disabled)
            return false;

        setValueFromLocalPosition(e.MousePosition);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left || !isPointerDown || currentNumber.Disabled)
            return false;

        IsDragging = true;
        UpdateVisualState();
        setValueFromLocalPosition(e.MousePosition);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDrag(DragEvent e)
    {
        if (!IsDragging || currentNumber.Disabled)
            return false;

        setValueFromLocalPosition(e.MousePosition);
        return true;
    }

    /// <inheritdoc />
    protected override void OnDragEnd(DragEndEvent e)
    {
        if (IsDragging || isPointerDown)
        {
            isPointerDown = false;
            IsDragging = false;
            UpdateVisualState();
        }
    }

    /// <inheritdoc />
    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (isPointerDown || IsDragging)
        {
            isPointerDown = false;
            IsDragging = false;
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnScroll(ScrollEvent e)
    {
        if (!EnableWheelStepping || currentNumber.Disabled)
            return false;

        var delta = e.ScrollDelta.Y;

        if (MathF.Abs(delta) <= 1e-5f)
            return false;

        stepBy(delta > 0f ? 1 : -1);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (!HasFocus || currentNumber.Disabled)
            return false;

        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != KeyModifiers.None)
            return false;

        switch (e.Key)
        {
            case Key.Left:
            case Key.Down:
                stepBy(-1);
                return true;

            case Key.Right:
            case Key.Up:
                stepBy(1);
                return true;

            case Key.PageDown:
                stepBy(-PageStepMultiplier);
                return true;

            case Key.PageUp:
                stepBy(PageStepMultiplier);
                return true;

            case Key.Home:
                currentNumber.Value = currentNumber.MinValue;
                return true;

            case Key.End:
                currentNumber.Value = currentNumber.MaxValue;
                return true;

            default:
                return false;
        }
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
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            detachCurrentNumber(currentNumber, ownsCurrentNumber);
            isPointerDown = false;
            IsDragging = false;
        }

        base.Dispose(disposing);
    }

    private void attachCurrentNumber(BindableNumber<T> number)
    {
        number.ValueChanged += onValueChangedAction;
        number.DisabledChanged += onDisabledChangedAction;
        number.MinValueChanged += onRangeChangedAction;
        number.MaxValueChanged += onRangeChangedAction;
        number.PrecisionChanged += onRangeChangedAction;
    }

    private void detachCurrentNumber(BindableNumber<T> number, bool unbindOwned)
    {
        number.ValueChanged -= onValueChangedAction;
        number.DisabledChanged -= onDisabledChangedAction;
        number.MinValueChanged -= onRangeChangedAction;
        number.MaxValueChanged -= onRangeChangedAction;
        number.PrecisionChanged -= onRangeChangedAction;

        if (unbindOwned)
            number.UnbindBindings();
    }

    private void onValueChanged(ValueChangedEvent<T> change)
        => markLayoutDirty();

    private void onDisabledChanged(bool disabled)
    {
        if (disabled)
        {
            isPointerDown = false;
            IsDragging = false;
        }

        UpdateVisualState();
    }

    private void onRangeChanged(T value)
        => markLayoutDirty();

    private void markLayoutDirty()
        => visualLayoutDirty = true;

    private void syncDefaultFocusIndicator()
    {
        if (defaultFocusIndicator is null)
            return;

        defaultFocusIndicator.CornerRadius = CornerRadius.HasRounding ? CornerRadius : new CornerRadius(default_focus_corner_radius);
        defaultFocusIndicator.BorderThickness = FocusBorderThickness;
        defaultFocusIndicator.MaskingSmoothness = MaskingSmoothness;
    }

    private void syncVisualLayout()
    {
        visualLayoutDirty = false;

        if (Track is null || Fill is null || Thumb is null)
            return;

        var normalized = (float)computeNormalizedValue();
        var thumbRadius = ThumbSize * 0.5f;

        if (Direction == Direction.Horizontal)
        {
            var usableLength = MathF.Max(0f, DrawSize.X - ThumbSize);

            Track.Anchor = Anchor.CentreLeft;
            Track.Origin = Anchor.CentreLeft;
            Track.Position = new Vector2(thumbRadius, 0f);
            Track.Size = new Vector2(usableLength, TrackThickness);

            Fill.Anchor = Anchor.CentreLeft;
            Fill.Origin = Anchor.CentreLeft;
            Fill.Position = new Vector2(thumbRadius, 0f);
            Fill.Size = new Vector2(usableLength * normalized, TrackThickness);

            Thumb.Anchor = Anchor.CentreLeft;
            Thumb.Origin = Anchor.Centre;
            Thumb.Position = new Vector2(thumbRadius + (usableLength * normalized), 0f);
            Thumb.Size = new Vector2(ThumbSize, ThumbSize);
        }
        else
        {
            var usableLength = MathF.Max(0f, DrawSize.Y - ThumbSize);

            Track.Anchor = Anchor.TopCentre;
            Track.Origin = Anchor.TopCentre;
            Track.Position = new Vector2(0f, thumbRadius);
            Track.Size = new Vector2(TrackThickness, usableLength);

            Fill.Anchor = Anchor.BottomCentre;
            Fill.Origin = Anchor.BottomCentre;
            Fill.Position = new Vector2(0f, -thumbRadius);
            Fill.Size = new Vector2(TrackThickness, usableLength * normalized);

            Thumb.Anchor = Anchor.TopCentre;
            Thumb.Origin = Anchor.Centre;
            Thumb.Position = new Vector2(0f, thumbRadius + (usableLength * (1f - normalized)));
            Thumb.Size = new Vector2(ThumbSize, ThumbSize);
        }
    }

    private double computeNormalizedValue()
    {
        var min = double.CreateChecked(currentNumber.MinValue);
        var max = double.CreateChecked(currentNumber.MaxValue);
        var range = max - min;

        if (!double.IsFinite(range) || range <= 0.0)
            return 0.0;

        var value = double.CreateChecked(currentNumber.Value);
        return Math.Clamp((value - min) / range, 0.0, 1.0);
    }

    private void setValueFromLocalPosition(Vector2 localPosition)
    {
        var min = double.CreateChecked(currentNumber.MinValue);
        var max = double.CreateChecked(currentNumber.MaxValue);
        var range = max - min;

        if (!double.IsFinite(range) || range <= 0.0)
            return;

        var thumbRadius = ThumbSize * 0.5f;
        double normalized;

        if (Direction == Direction.Horizontal)
        {
            var usableLength = MathF.Max(0f, DrawSize.X - ThumbSize);
            normalized = usableLength > 0f
                ? Math.Clamp((localPosition.X - thumbRadius) / usableLength, 0.0, 1.0)
                : 0.0;
        }
        else
        {
            var usableLength = MathF.Max(0f, DrawSize.Y - ThumbSize);
            normalized = usableLength > 0f
                ? Math.Clamp(1.0 - ((localPosition.Y - thumbRadius) / usableLength), 0.0, 1.0)
                : 0.0;
        }

        currentNumber.Value = fromDouble(min + (normalized * range));
    }

    private void stepBy(int steps)
    {
        var min = double.CreateChecked(currentNumber.MinValue);
        var max = double.CreateChecked(currentNumber.MaxValue);
        var range = max - min;

        if (!double.IsFinite(range) || range <= 0.0)
            return;

        var step = resolveStep(range);

        if (!double.IsFinite(step) || step <= 0.0)
            return;

        var current = double.CreateChecked(currentNumber.Value);
        var target = Math.Clamp(current + (steps * step), min, max);
        currentNumber.Value = fromDouble(target);
    }

    private double resolveStep(double range)
    {
        var explicitStep = double.CreateChecked(KeyboardStep);

        if (explicitStep > 0.0)
            return explicitStep;

        var precision = double.CreateChecked(currentNumber.Precision);

        if (precision > 0.0)
            return precision;

        var defaultStep = range * 0.05;
        return isFloatingPointType()
            ? defaultStep
            : Math.Max(1.0, Math.Round(defaultStep, MidpointRounding.AwayFromZero));
    }

    private static T fromDouble(double value)
    {
        if (typeof(T) == typeof(float))
            return T.CreateSaturating((float)value);

        if (typeof(T) == typeof(double))
            return T.CreateSaturating(value);

        if (typeof(T) == typeof(decimal))
            return T.CreateSaturating((decimal)value);

        return T.CreateSaturating(Math.Round(value, MidpointRounding.AwayFromZero));
    }

    private static bool isFloatingPointType()
        => typeof(T) == typeof(float) || typeof(T) == typeof(double) || typeof(T) == typeof(decimal);
}
