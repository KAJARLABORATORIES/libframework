using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A concrete interactive button control with a customizable background, centered <see cref="SpriteText"/> label,
/// focus outline, and built-in hover, pressed, disabled, and focused visual states.
/// </summary>
public class Button : ClickableContainer
{
    private const float default_width = 140f;
    private const float default_height = 36f;
    private const float default_corner_radius = 6f;
    private const float default_focus_border_thickness = 2f;

    private readonly Container content;
    private Container? defaultFocusIndicator;

    /// <summary>
    /// Initializes a new instance of the <see cref="Button"/> class.
    /// </summary>
    public Button()
    {
        Size = new Vector2(default_width, default_height);
        Masking = true;
        CornerRadius = default_corner_radius;
        content = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Depth = 0f,
        };
        AddInternal(content);
    }

    /// <summary>
    /// Gets or sets the text displayed on the button label.
    /// <see langword="null"/> values are normalized to <see cref="string.Empty"/>.
    /// </summary>
    public string Text
    {
        get => field;
        set
        {
            var normalized = value ?? string.Empty;

            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            Label?.Text = normalized;
        }
    } = string.Empty;

    /// <summary>
    /// Gets or sets the font used by the button label.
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
        }
    } = FontUsage.DEFAULT;

    /// <summary>
    /// Gets or sets the background tint color in the resting enabled state.
    /// </summary>
    public Color4 BackgroundColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x2E3440FF);

    /// <summary>
    /// Gets or sets the background tint color while hovered.
    /// </summary>
    public Color4 HoverColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x3B4252FF);

    /// <summary>
    /// Gets or sets the background tint color while pressed.
    /// </summary>
    public Color4 PressedColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x232833FF);

    /// <summary>
    /// Gets or sets the background tint color while disabled.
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
    } = Color4.FromRgba(0x1E222AFF);

    /// <summary>
    /// Gets or sets the focus border color displayed when this button holds keyboard focus.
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
    } = Color4.FromRgba(0x88C0D0FF);

    /// <summary>
    /// Gets or sets the focus border thickness in local units for the default focus indicator.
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
    /// Gets or sets the label color while <see cref="ClickableContainer.Enabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 TextColor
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
    /// Gets or sets the label color while <see cref="ClickableContainer.Enabled"/> is <see langword="false"/>.
    /// </summary>
    public Color4 DisabledTextColor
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

    /// <inheritdoc />
    protected override Container<Drawable> Content => content;

    /// <summary>
    /// Gets the internal background drawable created by <see cref="CreateBackground"/> once loaded.
    /// </summary>
    protected internal Drawable? Background { get; private set; }

    /// <summary>
    /// Gets the internal <see cref="SpriteText"/> label created by <see cref="CreateLabel"/> once loaded.
    /// </summary>
    protected internal SpriteText? Label { get; private set; }

    /// <summary>
    /// Gets the internal focus indicator created by <see cref="CreateFocusIndicator"/> once loaded.
    /// </summary>
    protected internal Drawable? FocusIndicator { get; private set; }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        Background = CreateBackground();
        Background.Depth = 2f;
        AddInternal(Background);

        Label = CreateLabel();
        Label.Depth = 1f;
        Label.Text = Text;
        Label.Font = Font;
        AddInternal(Label);

        FocusIndicator = CreateFocusIndicator();

        if (!ReferenceEquals(FocusIndicator, defaultFocusIndicator))
            defaultFocusIndicator = null;

        if (FocusIndicator is not null)
        {
            FocusIndicator.Depth = -1f;
            AddInternal(FocusIndicator);
        }

        syncDefaultFocusIndicator();
        UpdateVisualState();
    }

    /// <summary>
    /// Creates the background drawable for this button.
    /// </summary>
    protected virtual Drawable CreateBackground()
        => new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

    /// <summary>
    /// Creates the <see cref="SpriteText"/> label for this button.
    /// </summary>
    protected virtual SpriteText CreateLabel()
        => new()
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };

    /// <summary>
    /// Creates the focus outline drawable shown when this button holds keyboard focus,
    /// or <see langword="null"/> to omit a focus indicator.
    /// </summary>
    protected virtual Drawable? CreateFocusIndicator()
    {
        var indicator = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = CornerRadius,
            BorderThickness = FocusBorderThickness,
            BorderColor = Color4.WHITE,
        };

        defaultFocusIndicator = indicator;
        return indicator;
    }

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if (source == InvalidationSource.Self && (invalidation & Invalidation.DrawNode) != Invalidation.None)
            syncDefaultFocusIndicator();
    }

    /// <inheritdoc />
    protected override void UpdateVisualState()
    {
        var enabled = Enabled.Value;

        Background?.Color = !enabled
            ? DisabledColor
            : IsPressed
                ? PressedColor
                : IsHovered
                    ? HoverColor
                    : BackgroundColor;

        Label?.Color = enabled ? TextColor : DisabledTextColor;

        if (FocusIndicator is not null)
        {
            FocusIndicator.Color = FocusColor;
            FocusIndicator.Alpha = HasFocus && enabled ? 1f : 0f;
        }
    }

    private void syncDefaultFocusIndicator()
    {
        if (defaultFocusIndicator is null)
            return;

        defaultFocusIndicator.CornerRadius = CornerRadius;
        defaultFocusIndicator.BorderThickness = FocusBorderThickness;
        defaultFocusIndicator.MaskingSmoothness = MaskingSmoothness;
    }
}
