using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A pill-shaped on/off toggle switch control backed by <see cref="Bindables.BindableBool"/>
/// with customizable track, sliding thumb, focus outline, and optional label.
/// </summary>
public class ToggleSwitch : ToggleControl
{
    private static readonly Vector2 default_track_size = new(42f, 22f);
    private const float default_thumb_padding = 3f;
    private const float default_track_border_thickness = 1.5f;

    private RoundedBox? defaultTrack;

    /// <summary>
    /// Gets or sets the width and height of the pill track in local units.
    /// Defaults to <c>(42, 22)</c>.
    /// </summary>
    public Vector2 TrackSize
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0f || value.Y <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "TrackSize components must be finite and positive.");

            if (field == value)
                return;

            field = value;
            syncThumbLayout();
            InvalidateToggleLayout();
        }
    } = default_track_size;

    /// <summary>
    /// Gets or sets the interior padding in local units between the pill track edge and the sliding thumb.
    /// Defaults to <c>3</c>.
    /// </summary>
    public float ThumbPadding
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "ThumbPadding must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            syncThumbLayout();
        }
    } = default_thumb_padding;

    /// <summary>
    /// Gets or sets the border thickness in local units of the default pill track.
    /// Defaults to <c>1.5</c>.
    /// </summary>
    public float TrackBorderThickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "TrackBorderThickness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            defaultTrack?.BorderThickness = value;
        }
    } = default_track_border_thickness;

    /// <summary>
    /// Gets or sets the track fill color when off and enabled.
    /// </summary>
    public Color4 OffTrackColor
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
    /// Gets or sets the track border color when off and enabled.
    /// </summary>
    public Color4 OffBorderColor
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
    /// Gets or sets the track fill color when on and enabled.
    /// </summary>
    public Color4 OnTrackColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x238636FF);

    /// <summary>
    /// Gets or sets the track border color when on and enabled.
    /// </summary>
    public Color4 OnBorderColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x3FB950FF);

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
    /// Gets or sets the thumb color while hovered or pressed.
    /// </summary>
    public Color4 HoverThumbColor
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
    /// Gets or sets the track color when <see cref="Bindables.Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 DisabledTrackColor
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
    /// Gets or sets the thumb color when <see cref="Bindables.Bindable{T}.Disabled"/> is <see langword="true"/>.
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
    /// Gets the internal track drawable created by <see cref="CreateTrack"/> once loaded.
    /// </summary>
    protected internal Drawable? Track { get; private set; }

    /// <summary>
    /// Gets the internal sliding thumb drawable created by <see cref="CreateThumb"/> once loaded.
    /// </summary>
    protected internal Drawable? Thumb { get; private set; }

    /// <inheritdoc />
    protected override Vector2 IndicatorSize => TrackSize;

    /// <inheritdoc />
    protected override CornerRadius FocusIndicatorCornerRadius => float.MaxValue;

    /// <inheritdoc />
    protected override Drawable CreateIndicator()
    {
        var container = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        Track = CreateTrack();
        if (!ReferenceEquals(Track, defaultTrack))
            defaultTrack = null;
        Track.Depth = 1f;
        container.Add(Track);

        Thumb = CreateThumb();
        Thumb.Anchor = Anchor.CentreLeft;
        Thumb.Origin = Anchor.CentreLeft;
        Thumb.Depth = 0f;
        container.Add(Thumb);

        syncThumbLayout();
        return container;
    }

    /// <summary>
    /// Creates the pill track drawable for this toggle switch.
    /// </summary>
    protected virtual Drawable CreateTrack()
    {
        var track = new RoundedBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = float.MaxValue,
            BorderThickness = TrackBorderThickness,
        };
        defaultTrack = track;
        return track;
    }

    /// <summary>
    /// Creates the sliding thumb drawable for this toggle switch.
    /// </summary>
    protected virtual Drawable CreateThumb()
        => new RoundedBox
        {
            CornerRadius = float.MaxValue,
        };

    /// <inheritdoc />
    protected override void UpdateVisualState()
    {
        base.UpdateVisualState();

        var disabled = Current.Disabled;
        var isOn = Value;

        Track?.Color = disabled
            ? DisabledTrackColor
            : isOn
                ? OnTrackColor
                : OffTrackColor;

        defaultTrack?.BorderColor = disabled
            ? OffBorderColor.WithAlpha(0.5f)
            : isOn
                ? OnBorderColor
                : OffBorderColor;

        Thumb?.Color = disabled
            ? DisabledThumbColor
            : IsHovered || IsPressed
                ? HoverThumbColor
                : ThumbColor;

        syncThumbLayout();
    }

    private void syncThumbLayout()
    {
        if (Thumb is null)
            return;

        var thumbDiameter = MathF.Max(2f, TrackSize.Y - (ThumbPadding * 2f));
        var maxTravel = MathF.Max(0f, TrackSize.X - thumbDiameter - (ThumbPadding * 2f));
        var x = Value ? ThumbPadding + maxTravel : ThumbPadding;

        Thumb.Size = new Vector2(thumbDiameter, thumbDiameter);
        Thumb.Position = new Vector2(x, 0f);
    }
}
