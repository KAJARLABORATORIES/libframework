using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A masked scrollable <see cref="Container{T}"/> supporting frame-rate-independent exponential damping,
/// mouse wheel scrolling, optional drag-to-scroll, keyboard navigation, programmatic scroll helpers,
/// and a customizable proportional <see cref="UI.Scrollbar"/>.
/// </summary>
/// <typeparam name="T">The base type of child drawables placed inside the scrollable content container.</typeparam>
public class ScrollContainer<T> : Container<T>
    where T : Drawable
{
    private const float snap_threshold = 1e-2f;
    private const float default_scroll_distance = 80f;
    private const float default_decay_scroll = 0.01f;
    private const float default_decay_jump = 0.01f;
    private const float default_decay_clamp = 0.012f;

    private readonly Action<float, bool> onScrollbarScrollRequestedAction;

    private float activeDecay = default_decay_scroll;
    private bool isDraggingContent;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScrollContainer{T}"/> class.
    /// </summary>
    /// <param name="direction">The scroll axis (<see cref="Direction.Vertical"/> or <see cref="Direction.Horizontal"/>).</param>
    public ScrollContainer(Direction direction = Direction.Vertical)
    {
        if (direction is not (Direction.Horizontal or Direction.Vertical))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unsupported scroll direction.");

        onScrollbarScrollRequestedAction = onScrollbarScrollRequested;

        Masking = true;
        ScrollContent = new Container<T>
        {
            Depth = 1f,
        };
        AddInternal(ScrollContent);

        Direction = direction;
        applyContentDirectionLayout();
    }

    /// <summary>
    /// Gets or sets the axis along which this container scrolls.
    /// </summary>
    public Direction Direction
    {
        get => field;
        set
        {
            if (value is not (Direction.Horizontal or Direction.Vertical))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported scroll direction.");

            if (field == value)
                return;

            field = value;
            isDraggingContent = false;
            Current = 0f;
            Target = 0f;
            applyContentDirectionLayout();
            syncContentPosition();

            Scrollbar?.Direction = value;
            syncScrollbarState();
        }
    }

    /// <summary>
    /// Gets the current smoothed scroll offset in local units from the start of content.
    /// </summary>
    public float Current { get; private set; }

    /// <summary>
    /// Gets the target scroll offset in local units toward which <see cref="Current"/> converges.
    /// </summary>
    public float Target { get; private set; }

    /// <summary>
    /// Gets the size of the visible viewport along the scroll axis.
    /// </summary>
    public float DisplayableContent
        => MathF.Max(0f, Direction == Direction.Vertical ? ChildSize.Y : ChildSize.X);

    /// <summary>
    /// Gets the total size of <see cref="ScrollContent"/> along the scroll axis.
    /// </summary>
    public float AvailableContent
        => MathF.Max(0f, Direction == Direction.Vertical ? ScrollContent.DrawSize.Y : ScrollContent.DrawSize.X);

    /// <summary>
    /// Gets the maximum valid scroll offset (<c>max(0, AvailableContent - DisplayableContent)</c>).
    /// </summary>
    public float ScrollableExtent
        => MathF.Max(0f, AvailableContent - DisplayableContent);

    /// <summary>
    /// Gets or sets the scroll distance in local units applied per mouse-wheel notch or arrow key press.
    /// Defaults to <c>80</c>.
    /// </summary>
    public float ScrollDistance
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "ScrollDistance must be finite and non-negative.");

            field = value;
        }
    } = default_scroll_distance;

    /// <summary>
    /// Gets or sets the maximum elastic overscroll distance permitted beyond <c>[0, ScrollableExtent]</c>
    /// during wheel or drag scrolling. Defaults to <c>0</c> (strict clamping).
    /// </summary>
    public float ClampExtension
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "ClampExtension must be finite and non-negative.");

            field = value;
        }
    }

    /// <summary>
    /// Gets or sets the exponential decay rate (per millisecond) used for mouse-wheel scrolling.
    /// </summary>
    public float DistanceDecayScroll
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DistanceDecayScroll must be finite and positive.");

            field = value;
        }
    } = default_decay_scroll;

    /// <summary>
    /// Gets or sets the exponential decay rate (per millisecond) used for programmatic jumps and track clicks.
    /// </summary>
    public float DistanceDecayJump
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DistanceDecayJump must be finite and positive.");

            field = value;
        }
    } = default_decay_jump;

    /// <summary>
    /// Gets or sets the exponential decay rate (per millisecond) used when returning from elastic overscroll.
    /// </summary>
    public float DistanceDecayClamp
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "DistanceDecayClamp must be finite and positive.");

            field = value;
        }
    } = default_decay_clamp;

    /// <summary>
    /// Gets or sets a value indicating whether dragging inside the viewport scrolls content.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool DragToScroll { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the scrollbar is displayed when content exceeds the viewport.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool ScrollbarVisible
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            syncScrollbarState();
        }
    } = true;

    /// <inheritdoc />
    public override bool AcceptsFocus => true;

    /// <summary>
    /// Gets the inner auto-sized container holding user-supplied scrollable children.
    /// </summary>
    protected Container<T> ScrollContent { get; }

    /// <inheritdoc />
    protected override Container<T> Content => ScrollContent;

    /// <summary>
    /// Gets the scrollbar instance created by <see cref="CreateScrollbar"/> once loaded.
    /// </summary>
    protected internal Scrollbar? Scrollbar { get; private set; }

    /// <summary>
    /// Returns <see langword="true"/> when <see cref="Current"/> is at or within <paramref name="lenience"/> of the start (<c>0</c>).
    /// </summary>
    public bool IsScrolledToStart(float lenience = 1e-3f)
        => Current <= lenience;

    /// <summary>
    /// Returns <see langword="true"/> when <see cref="Current"/> is at or within <paramref name="lenience"/> of <see cref="ScrollableExtent"/>.
    /// </summary>
    public bool IsScrolledToEnd(float lenience = 1e-3f)
        => Current >= ScrollableExtent - lenience;

    /// <summary>
    /// Computes the start coordinate of <paramref name="drawable"/> along the scroll axis inside <see cref="ScrollContent"/>.
    /// </summary>
    public float GetChildPosInContent(Drawable drawable)
    {
        getChildBoundsInContent(drawable, out var start, out _);
        return start;
    }

    /// <summary>
    /// Scrolls to <paramref name="value"/> (clamped to <c>[0, ScrollableExtent]</c>), either smoothly or immediately.
    /// </summary>
    public void ScrollTo(float value, bool animated = true)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Scroll target must be finite.");

        var clamped = clampStrict(value);
        Target = clamped;
        activeDecay = DistanceDecayJump;

        if (!animated)
        {
            Current = clamped;
            syncContentPosition();
            syncScrollbarState();
        }
    }

    /// <summary>
    /// Scrolls so that the start of <paramref name="drawable"/> aligns with the start of the viewport.
    /// </summary>
    public void ScrollTo(Drawable drawable, bool animated = true)
        => ScrollTo(GetChildPosInContent(drawable), animated);

    /// <summary>
    /// Scrolls the minimum amount required to bring <paramref name="drawable"/> completely inside the viewport.
    /// Does nothing if <paramref name="drawable"/> is already fully visible.
    /// </summary>
    public void ScrollIntoView(Drawable drawable, bool animated = true)
    {
        getChildBoundsInContent(drawable, out var childStart, out var childEnd);

        var viewSize = DisplayableContent;
        var viewStart = Target;
        var viewEnd = viewStart + viewSize;

        if (childStart >= viewStart && childEnd <= viewEnd)
            return;

        var childSize = childEnd - childStart;

        if (childStart < viewStart || childSize >= viewSize)
            ScrollTo(childStart, animated);
        else
            ScrollTo(childEnd - viewSize, animated);
    }

    /// <summary>
    /// Scrolls to the start (<c>0</c>) of the scrollable content.
    /// </summary>
    public void ScrollToStart(bool animated = true)
        => ScrollTo(0f, animated);

    /// <summary>
    /// Scrolls to the end (<see cref="ScrollableExtent"/>) of the scrollable content.
    /// </summary>
    public void ScrollToEnd(bool animated = true)
        => ScrollTo(ScrollableExtent, animated);

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        Scrollbar = CreateScrollbar();
        Scrollbar.Direction = Direction;
        Scrollbar.Depth = -1f;
        Scrollbar.ScrollRequested += onScrollbarScrollRequestedAction;
        AddInternal(Scrollbar);

        syncContentPosition();
        syncScrollbarState();
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        var elapsed = Math.Max(0.0, ElapsedFrameTime);

        if (!isDraggingContent)
        {
            var extent = ScrollableExtent;
            var strictTarget = Math.Clamp(Target, 0f, extent);

            if (!Target.Equals(strictTarget))
            {
                Target = damp(Target, strictTarget, DistanceDecayClamp, elapsed);

                if (MathF.Abs(Target - strictTarget) <= snap_threshold)
                    Target = strictTarget;
            }

            if (!Current.Equals(Target))
            {
                var decay = !Target.Equals(strictTarget) ? DistanceDecayClamp : activeDecay;
                Current = damp(Current, Target, decay, elapsed);

                if (MathF.Abs(Current - Target) <= snap_threshold)
                    Current = Target;
            }
        }

        syncContentPosition();
    }

    /// <inheritdoc />
    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();

        if (!isDraggingContent)
        {
            var minAllowed = -ClampExtension;
            var maxAllowed = ScrollableExtent + ClampExtension;
            var clampedTarget = Math.Clamp(Target, minAllowed, maxAllowed);

            if (!Target.Equals(clampedTarget))
            {
                Target = clampedTarget;

                if (ClampExtension == 0f && Current > maxAllowed)
                    Current = maxAllowed;
            }
        }

        syncContentPosition();
        syncScrollbarState();
    }

    /// <summary>
    /// Creates the <see cref="UI.Scrollbar"/> child used by this container.
    /// </summary>
    protected virtual Scrollbar CreateScrollbar()
        => new(Direction);

    /// <inheritdoc />
    protected override bool OnScroll(ScrollEvent e)
    {
        var extent = ScrollableExtent;

        if (extent <= 0f)
            return false;

        var rawDelta = Direction == Direction.Vertical
            ? -e.ScrollDelta.Y
            : e.ScrollDelta.X != 0f
                ? e.ScrollDelta.X
                : -e.ScrollDelta.Y;

        if (rawDelta == 0f)
            return false;

        var nextTarget = clampWithExtension(Target + (rawDelta * ScrollDistance), extent);

        if (nextTarget.Equals(Target) && ClampExtension == 0f)
            return false;

        Target = nextTarget;
        activeDecay = DistanceDecayScroll;
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDragStart(DragStartEvent e)
    {
        if (!DragToScroll || e.Button != MouseButton.Left || ScrollableExtent <= 0f)
            return false;

        isDraggingContent = true;
        applyDragDelta(getAxisCoordinate(e.Delta));
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDrag(DragEvent e)
    {
        if (!isDraggingContent)
            return false;

        applyDragDelta(getAxisCoordinate(e.Delta));
        return true;
    }

    /// <inheritdoc />
    protected override void OnDragEnd(DragEndEvent e)
    {
        if (!isDraggingContent)
            return;

        isDraggingContent = false;

        var strict = clampStrict(Target);

        if (!Target.Equals(strict))
            activeDecay = DistanceDecayClamp;
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (!HasFocus || ScrollableExtent <= 0f)
            return false;

        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super)) != KeyModifiers.None)
            return false;

        switch (e.Key)
        {
            case Key.Home:
                ScrollToStart();
                return true;

            case Key.End:
                ScrollToEnd();
                return true;

            case Key.PageUp:
                ScrollTo(Target - DisplayableContent);
                return true;

            case Key.PageDown:
                ScrollTo(Target + DisplayableContent);
                return true;

            case Key.Up when Direction == Direction.Vertical:
            case Key.Left when Direction == Direction.Horizontal:
                ScrollTo(Target - ScrollDistance);
                return true;

            case Key.Down when Direction == Direction.Vertical:
            case Key.Right when Direction == Direction.Horizontal:
                ScrollTo(Target + ScrollDistance);
                return true;

            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            Scrollbar?.ScrollRequested -= onScrollbarScrollRequestedAction;
            isDraggingContent = false;
        }

        base.Dispose(disposing);
    }

    private void applyContentDirectionLayout()
    {
        ScrollContent.AutoSizeAxes = Axes.None;
        ScrollContent.RelativeSizeAxes = Axes.None;

        if (Direction == Direction.Vertical)
        {
            ScrollContent.Size = new Vector2(1f, 0f);
            ScrollContent.RelativeSizeAxes = Axes.X;
            ScrollContent.AutoSizeAxes = Axes.Y;
        }
        else
        {
            ScrollContent.Size = new Vector2(0f, 1f);
            ScrollContent.RelativeSizeAxes = Axes.Y;
            ScrollContent.AutoSizeAxes = Axes.X;
        }
    }

    private void applyDragDelta(float pointerAxisDelta)
    {
        var next = clampWithExtension(Target - pointerAxisDelta, ScrollableExtent);
        Target = next;
        Current = next;
        activeDecay = DistanceDecayScroll;
        syncContentPosition();
        syncScrollbarState();
    }

    private void onScrollbarScrollRequested(float targetOffset, bool animated)
    {
        isDraggingContent = false;
        ScrollTo(targetOffset, animated);
    }

    private void syncContentPosition()
    {
        var desired = Direction == Direction.Vertical
            ? new Vector2(0f, -Current)
            : new Vector2(-Current, 0f);

        if (ScrollContent.Position != desired)
            ScrollContent.Position = desired;
    }

    private void syncScrollbarState()
    {
        if (Scrollbar is null)
            return;

        var available = AvailableContent;
        var displayable = DisplayableContent;
        var extent = MathF.Max(0f, available - displayable);
        var targetAlpha = ScrollbarVisible && extent > 0f ? 1f : 0f;

        if (!Scrollbar.Alpha.Equals(targetAlpha))
            Scrollbar.Alpha = targetAlpha;

        Scrollbar.UpdateMetrics(Current, available, displayable);
    }

    private void getChildBoundsInContent(Drawable drawable, out float start, out float end)
    {
        ArgumentNullException.ThrowIfNull(drawable);

        _ = ScrollContent.DrawSize;

        var transform = Matrix3x2.Identity;
        Drawable? current = drawable;

        while (current is not null && !ReferenceEquals(current, ScrollContent))
        {
            transform *= current.LocalTransform;
            current = current.Parent;
        }

        if (!ReferenceEquals(current, ScrollContent))
            throw new ArgumentException("Drawable is not a descendant of this ScrollContainer's content.", nameof(drawable));

        var rect = drawable.DrawRectangle;
        var p0 = Vector2.Transform(new Vector2(rect.Left, rect.Top), transform);
        var p1 = Vector2.Transform(new Vector2(rect.Right, rect.Top), transform);
        var p2 = Vector2.Transform(new Vector2(rect.Right, rect.Bottom), transform);
        var p3 = Vector2.Transform(new Vector2(rect.Left, rect.Bottom), transform);

        if (Direction == Direction.Vertical)
        {
            start = MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y));
            end = MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y));
        }
        else
        {
            start = MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X));
            end = MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X));
        }
    }

    private float clampStrict(float value)
        => Math.Clamp(value, 0f, ScrollableExtent);

    private float clampWithExtension(float value, float extent)
        => Math.Clamp(value, -ClampExtension, extent + ClampExtension);

    private float getAxisCoordinate(Vector2 vector)
        => Direction == Direction.Vertical ? vector.Y : vector.X;

    private static float damp(float current, float target, float decayPerMillisecond, double elapsedMilliseconds)
    {
        if (elapsedMilliseconds <= 0.0 || current.Equals(target))
            return current;

        var factor = 1f - MathF.Exp((float)(-decayPerMillisecond * elapsedMilliseconds));
        return current + ((target - current) * factor);
    }
}

/// <summary>
/// A non-generic <see cref="ScrollContainer{T}"/> holding arbitrary <see cref="Drawable"/> children.
/// </summary>
public class ScrollContainer : ScrollContainer<Drawable>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ScrollContainer"/> class.
    /// </summary>
    /// <param name="direction">The scroll axis (<see cref="Direction.Vertical"/> or <see cref="Direction.Horizontal"/>).</param>
    public ScrollContainer(Direction direction = Direction.Vertical)
        : base(direction)
    {
    }
}
