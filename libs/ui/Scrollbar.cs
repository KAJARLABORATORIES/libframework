using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A proportional, draggable scrollbar displaying scroll progress and allowing pointer drag and track-jump navigation.
/// </summary>
public class Scrollbar : CompositeDrawable
{
    private const float default_thickness = 10f;
    private const float default_min_thumb_length = 24f;

    private float lastCurrent;
    private float lastAvailableContent;
    private float lastDisplayableContent;
    private float lastScrollableExtent;
    private float lastTrackLength = -1f;

    private float currentThumbOffset;
    private float currentThumbLength;
    private float thumbDragAnchorOffset;
    private bool isThumbPointerDown;
    private RoundedBox? defaultTrack;
    private RoundedBox? defaultThumb;

    /// <summary>
    /// Initializes a new instance of the <see cref="Scrollbar"/> class.
    /// </summary>
    /// <param name="direction">The axis along which this scrollbar operates.</param>
    public Scrollbar(Direction direction = Direction.Vertical)
    {
        if (direction is not (Direction.Horizontal or Direction.Vertical))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unsupported scrollbar direction.");

        Direction = direction;
        CornerRadius = float.MaxValue;
        applyDirectionLayout();
    }

    /// <summary>
    /// Occurs when the user drags the thumb or clicks the track, passing <c>(targetScrollOffset, animated)</c>.
    /// </summary>
    public event Action<float, bool>? ScrollRequested;

    /// <summary>
    /// Gets or sets the axis along which this scrollbar operates.
    /// </summary>
    public Direction Direction
    {
        get => field;
        set
        {
            if (value is not (Direction.Horizontal or Direction.Vertical))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported scrollbar direction.");

            if (field == value)
                return;

            field = value;
            isThumbPointerDown = false;
            IsThumbDragging = false;
            applyDirectionLayout();
            lastTrackLength = -1f;
            updateThumbLayout();
            UpdateVisualState();
        }
    }

    /// <summary>
    /// Gets or sets the cross-axis thickness of the scrollbar in local units.
    /// Defaults to <c>10</c>.
    /// </summary>
    public float Thickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Thickness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            applyDirectionLayout();
        }
    } = default_thickness;

    /// <summary>
    /// Gets or sets the minimum length of the proportional thumb in local units.
    /// Defaults to <c>24</c>.
    /// </summary>
    public float MinThumbLength
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "MinThumbLength must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            lastTrackLength = -1f;
            updateThumbLayout();
        }
    } = default_min_thumb_length;

    /// <summary>
    /// Gets or sets the tint color of the scrollbar background track.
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
    } = Color4.FromRgba(0x181C24AA);

    /// <summary>
    /// Gets or sets the tint color of the scrollbar thumb in its resting state.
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
    } = Color4.FromRgba(0x6E7681CC);

    /// <summary>
    /// Gets or sets the tint color of the scrollbar thumb while hovered.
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
    } = Color4.FromRgba(0x8B949EFF);

    /// <summary>
    /// Gets or sets the tint color of the scrollbar thumb while actively dragged.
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
    } = Color4.FromRgba(0xC9D1D9FF);

    /// <summary>
    /// Gets a value indicating whether the user is currently dragging the scrollbar thumb.
    /// </summary>
    public bool IsThumbDragging { get; private set; }

    /// <inheritdoc />
    public override bool HandlePositionalInput => true;

    /// <summary>
    /// Gets the internal track drawable created by <see cref="CreateTrack"/> once loaded.
    /// </summary>
    protected internal Drawable? Track { get; private set; }

    /// <summary>
    /// Gets the internal thumb drawable created by <see cref="CreateThumb"/> once loaded.
    /// </summary>
    protected internal Drawable? Thumb { get; private set; }

    /// <summary>
    /// Updates the scrollbar metrics and repositions/resizes <see cref="Thumb"/> when any metric changes.
    /// </summary>
    public void UpdateMetrics(float current, float availableContent, float displayableContent)
    {
        var sanitizedAvailable = MathF.Max(0f, availableContent);
        var sanitizedDisplayable = MathF.Max(0f, displayableContent);
        var trackLength = getTrackLength();

        if (lastCurrent.Equals(current)
            && lastAvailableContent.Equals(sanitizedAvailable)
            && lastDisplayableContent.Equals(sanitizedDisplayable)
            && lastTrackLength.Equals(trackLength))
        {
            return;
        }

        lastCurrent = current;
        lastAvailableContent = sanitizedAvailable;
        lastDisplayableContent = sanitizedDisplayable;
        lastScrollableExtent = MathF.Max(0f, sanitizedAvailable - sanitizedDisplayable);
        lastTrackLength = trackLength;

        updateThumbLayout();
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        Track = CreateTrack();

        if (!ReferenceEquals(Track, defaultTrack))
            defaultTrack = null;

        Track.Depth = 1f;
        AddInternal(Track);

        Thumb = CreateThumb();

        if (!ReferenceEquals(Thumb, defaultThumb))
            defaultThumb = null;

        Thumb.Depth = 0f;
        AddInternal(Thumb);

        syncDefaultChrome();
        lastTrackLength = -1f;
        updateThumbLayout();
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        var trackLength = getTrackLength();

        if (!lastTrackLength.Equals(trackLength))
        {
            lastTrackLength = trackLength;
            updateThumbLayout();
        }
    }

    /// <summary>
    /// Creates the background track drawable for this scrollbar.
    /// </summary>
    protected virtual Drawable CreateTrack()
    {
        var track = new RoundedBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = CornerRadius,
            Smoothness = MaskingSmoothness,
        };

        defaultTrack = track;
        return track;
    }

    /// <summary>
    /// Creates the proportional thumb drawable for this scrollbar.
    /// </summary>
    protected virtual Drawable CreateThumb()
    {
        var thumb = new RoundedBox
        {
            CornerRadius = CornerRadius,
            Smoothness = MaskingSmoothness,
        };

        defaultThumb = thumb;
        return thumb;
    }

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if (source == InvalidationSource.Self && (invalidation & Invalidation.DrawNode) != Invalidation.None)
            syncDefaultChrome();
    }

    private void syncDefaultChrome()
    {
        if (defaultTrack is not null)
        {
            defaultTrack.CornerRadius = CornerRadius;
            defaultTrack.Smoothness = MaskingSmoothness;
        }

        if (defaultThumb is not null)
        {
            defaultThumb.CornerRadius = CornerRadius;
            defaultThumb.Smoothness = MaskingSmoothness;
        }
    }

    /// <summary>
    /// Updates visual styling of <see cref="Track"/> and <see cref="Thumb"/> in response to hover or drag state changes.
    /// </summary>
    protected virtual void UpdateVisualState()
    {
        Track?.Color = TrackColor;

        Thumb?.Color = IsThumbDragging || isThumbPointerDown
            ? ThumbDragColor
            : IsHovered
                ? ThumbHoverColor
                : ThumbColor;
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

        var trackLength = getTrackLength();

        if (trackLength <= 0f || lastScrollableExtent <= 0f)
            return true;

        var localCoord = getAxisCoord(e.MousePosition);

        if (localCoord >= currentThumbOffset && localCoord <= currentThumbOffset + currentThumbLength)
        {
            isThumbPointerDown = true;
            thumbDragAnchorOffset = localCoord - currentThumbOffset;
            UpdateVisualState();
            return true;
        }

        var availableTrack = trackLength - currentThumbLength;

        if (availableTrack > 0f)
        {
            var desiredOffset = Math.Clamp(localCoord - (currentThumbLength * 0.5f), 0f, availableTrack);
            var targetScroll = (desiredOffset / availableTrack) * lastScrollableExtent;
            ScrollRequested?.Invoke(targetScroll, true);
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnMouseMove(MouseMoveEvent e)
    {
        if (!isThumbPointerDown || IsThumbDragging)
            return false;

        requestThumbDragScroll(getAxisCoord(e.MousePosition));
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left || !isThumbPointerDown || lastScrollableExtent <= 0f)
            return false;

        IsThumbDragging = true;
        UpdateVisualState();
        requestThumbDragScroll(getAxisCoord(e.MousePosition));
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDrag(DragEvent e)
    {
        if (!IsThumbDragging)
            return false;

        requestThumbDragScroll(getAxisCoord(e.MousePosition));
        return true;
    }

    /// <inheritdoc />
    protected override void OnDragEnd(DragEndEvent e)
    {
        if (IsThumbDragging || isThumbPointerDown)
        {
            isThumbPointerDown = false;
            IsThumbDragging = false;
            UpdateVisualState();
        }
    }

    /// <inheritdoc />
    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (isThumbPointerDown || IsThumbDragging)
        {
            isThumbPointerDown = false;
            IsThumbDragging = false;
            UpdateVisualState();
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnClick(ClickEvent e)
        => e.Button == MouseButton.Left;

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            ScrollRequested = null;
            isThumbPointerDown = false;
            IsThumbDragging = false;
        }

        base.Dispose(disposing);
    }

    private void applyDirectionLayout()
    {
        RelativeSizeAxes = Axes.None;

        if (Direction == Direction.Vertical)
        {
            Anchor = Anchor.TopRight;
            Origin = Anchor.TopRight;
            Size = new Vector2(Thickness, 1f);
            RelativeSizeAxes = Axes.Y;
        }
        else
        {
            Anchor = Anchor.BottomLeft;
            Origin = Anchor.BottomLeft;
            Size = new Vector2(1f, Thickness);
            RelativeSizeAxes = Axes.X;
        }
    }

    private void updateThumbLayout()
    {
        var trackLength = getTrackLength();

        if (trackLength <= 0f)
        {
            currentThumbOffset = 0f;
            currentThumbLength = 0f;
            return;
        }

        if (lastAvailableContent <= 0f || lastScrollableExtent <= 0f)
        {
            currentThumbLength = trackLength;
            currentThumbOffset = 0f;
        }
        else
        {
            var ratio = Math.Clamp(lastDisplayableContent / lastAvailableContent, 0f, 1f);
            var minLength = MathF.Min(MinThumbLength, trackLength);
            currentThumbLength = Math.Clamp(trackLength * ratio, minLength, trackLength);

            var availableTrack = MathF.Max(0f, trackLength - currentThumbLength);
            var progress = Math.Clamp(lastCurrent / lastScrollableExtent, 0f, 1f);
            currentThumbOffset = availableTrack * progress;
        }

        if (Thumb is null)
            return;

        Thumb.RelativeSizeAxes = Axes.None;

        if (Direction == Direction.Vertical)
        {
            Thumb.Size = new Vector2(1f, currentThumbLength);
            Thumb.RelativeSizeAxes = Axes.X;
            Thumb.Position = new Vector2(0f, currentThumbOffset);
        }
        else
        {
            Thumb.Size = new Vector2(currentThumbLength, 1f);
            Thumb.RelativeSizeAxes = Axes.Y;
            Thumb.Position = new Vector2(currentThumbOffset, 0f);
        }
    }

    private void requestThumbDragScroll(float localCoord)
    {
        var trackLength = getTrackLength();
        var availableTrack = trackLength - currentThumbLength;

        if (availableTrack <= 0f || lastScrollableExtent <= 0f)
            return;

        var desiredOffset = Math.Clamp(localCoord - thumbDragAnchorOffset, 0f, availableTrack);
        var targetScroll = (desiredOffset / availableTrack) * lastScrollableExtent;
        ScrollRequested?.Invoke(targetScroll, false);
    }

    private float getTrackLength()
        => Direction == Direction.Vertical ? DrawSize.Y : DrawSize.X;

    private float getAxisCoord(Vector2 localPoint)
        => Direction == Direction.Vertical ? localPoint.Y : localPoint.X;
}
