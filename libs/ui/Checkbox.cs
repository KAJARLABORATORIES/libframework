using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A rounded checkbox control backed by <see cref="Bindables.BindableBool"/> with customizable
/// box, checkmark, focus outline, and optional label.
/// </summary>
public class Checkbox : ToggleControl
{
    private const float default_box_size = 20f;
    private const float default_box_corner_radius = 5f;
    private const float default_box_border_thickness = 1.5f;

    private RoundedBox? defaultBox;

    /// <summary>
    /// Gets or sets the square width and height of the checkbox indicator in local units.
    /// Defaults to <c>20</c>.
    /// </summary>
    public float BoxSize
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "BoxSize must be finite and positive.");

            if (field.Equals(value))
                return;

            field = value;
            InvalidateToggleLayout();
        }
    } = default_box_size;

    /// <summary>
    /// Gets or sets the corner rounding radius applied to the default checkbox indicator and focus ring.
    /// Defaults to <c>5</c>.
    /// </summary>
    public CornerRadius BoxCornerRadius
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.TopLeft) || value.TopLeft < 0f
                || !float.IsFinite(value.TopRight) || value.TopRight < 0f
                || !float.IsFinite(value.BottomRight) || value.BottomRight < 0f
                || !float.IsFinite(value.BottomLeft) || value.BottomLeft < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "BoxCornerRadius components must be finite and non-negative.");
            }

            if (field == value)
                return;

            field = value;
            syncDefaultBoxGeometry();
            InvalidateToggleLayout();
        }
    } = default_box_corner_radius;

    /// <summary>
    /// Gets or sets the border thickness in local units of the default checkbox indicator.
    /// Defaults to <c>1.5</c>.
    /// </summary>
    public float BoxBorderThickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "BoxBorderThickness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            syncDefaultBoxGeometry();
        }
    } = default_box_border_thickness;

    /// <summary>
    /// Gets or sets the fill color while unchecked and enabled.
    /// </summary>
    public Color4 UncheckedColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x161B22FF);

    /// <summary>
    /// Gets or sets the border color while unchecked and enabled.
    /// </summary>
    public Color4 UncheckedBorderColor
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
    /// Gets or sets the border color while hovered and enabled.
    /// </summary>
    public Color4 HoverBorderColor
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
    /// Gets or sets the fill color while checked and enabled.
    /// </summary>
    public Color4 CheckedColor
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
    /// Gets or sets the border color while checked and enabled.
    /// </summary>
    public Color4 CheckedBorderColor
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
    /// Gets or sets the checkmark indicator color while checked.
    /// </summary>
    public Color4 CheckmarkColor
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
    /// Gets or sets the fill color while <see cref="Bindables.Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 DisabledColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x21262DFF);

    /// <summary>
    /// Gets the internal checkbox background drawable created by <see cref="CreateBox"/> once loaded.
    /// </summary>
    protected internal Drawable? Box { get; private set; }

    /// <summary>
    /// Gets the internal checkmark drawable created by <see cref="CreateCheckmark"/> once loaded.
    /// </summary>
    protected internal Drawable? Checkmark { get; private set; }

    /// <inheritdoc />
    protected override Vector2 IndicatorSize => new(BoxSize, BoxSize);

    /// <inheritdoc />
    protected override CornerRadius FocusIndicatorCornerRadius => BoxCornerRadius;

    /// <inheritdoc />
    protected override Drawable CreateIndicator()
    {
        var container = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        Box = CreateBox();
        if (!ReferenceEquals(Box, defaultBox))
            defaultBox = null;
        Box.Depth = 1f;
        container.Add(Box);

        Checkmark = CreateCheckmark();
        Checkmark.Depth = 0f;
        container.Add(Checkmark);

        syncDefaultBoxGeometry();
        return container;
    }

    /// <summary>
    /// Creates the outer checkbox box drawable.
    /// </summary>
    protected virtual Drawable CreateBox()
    {
        var box = new RoundedBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = BoxCornerRadius,
            BorderThickness = BoxBorderThickness,
        };
        defaultBox = box;
        return box;
    }

    /// <summary>
    /// Creates the inner checkmark indicator drawable shown when <see cref="ToggleControl.Value"/> is <see langword="true"/>.
    /// </summary>
    protected virtual Drawable CreateCheckmark()
        => new RoundedBox
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0.45f, 0.45f),
            CornerRadius = 2.5f,
        };

    /// <inheritdoc />
    protected override void UpdateVisualState()
    {
        base.UpdateVisualState();

        var disabled = Current.Disabled;
        var isChecked = Value;

        Box?.Color = disabled
            ? DisabledColor
            : isChecked
                ? CheckedColor
                : UncheckedColor;

        defaultBox?.BorderColor = disabled
            ? UncheckedBorderColor.WithAlpha(0.5f)
            : IsHovered || IsPressed
                ? HoverBorderColor
                : isChecked
                    ? CheckedBorderColor
                    : UncheckedBorderColor;

        if (Checkmark is not null)
        {
            Checkmark.Color = disabled ? DisabledLabelColor : CheckmarkColor;
            Checkmark.Alpha = isChecked ? 1f : 0f;
        }
    }

    private void syncDefaultBoxGeometry()
    {
        if (defaultBox is not null)
        {
            defaultBox.CornerRadius = BoxCornerRadius;
            defaultBox.BorderThickness = BoxBorderThickness;
        }
    }
}
