using System.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A <see cref="Container{T}"/> that automatically flows its present children vertically, horizontally,
/// or in wrapped rows while recomputing positions only when layout-affecting state is invalidated.
/// </summary>
/// <typeparam name="T">The base type of child drawables managed by this container.</typeparam>
public class FillFlowContainer<T> : Container<T>
    where T : Drawable
{
    private const float layout_epsilon = 1e-3f;

    private bool layoutDirty = true;
    private bool isUpdatingLayout;
    private bool isInAutoSizeLayout;

    /// <summary>
    /// Gets or sets the direction in which children are arranged.
    /// Defaults to <see cref="FillDirection.Full"/>.
    /// </summary>
    public FillDirection Direction
    {
        get => field;
        set
        {
            if (value is not (FillDirection.Full or FillDirection.Horizontal or FillDirection.Vertical))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported fill direction.");

            if (field == value)
                return;

            field = value;
            invalidateFlowLayout();
        }
    } = FillDirection.Full;

    /// <summary>
    /// Gets or sets the spacing in local units inserted between consecutive flow items (<c>X</c> horizontal, <c>Y</c> vertical).
    /// </summary>
    public Vector2 Spacing
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Spacing components must be finite.");

            if (field == value)
                return;

            field = value;
            invalidateFlowLayout();
        }
    }

    internal int LayoutRecomputeCount { get; private set; }

    /// <inheritdoc />
    protected override void UpdateLayoutBeforeAutoSize()
    {
        isInAutoSizeLayout = true;

        try
        {
            ensureFlowLayout();
        }
        finally
        {
            isInAutoSizeLayout = false;
        }
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();
        ensureFlowLayout();
    }

    /// <inheritdoc />
    protected override void UpdateAfterChildren()
    {
        ensureFlowLayout();
        base.UpdateAfterChildren();
        ensureFlowLayout();
    }

    /// <inheritdoc />
    protected override void OnChildrenChanged()
    {
        base.OnChildrenChanged();
        layoutDirty = true;
    }

    /// <inheritdoc />
    protected override void OnChildDepthChanged(Drawable child)
    {
        base.OnChildDepthChanged(child);
        layoutDirty = true;

        if (AutoSizeAxes != Axes.None)
            Invalidate(Invalidation.Geometry | Invalidation.MiscGeometry | Invalidation.DrawInfo);
    }

    /// <inheritdoc />
    protected override void OnChildInvalidated(Drawable child, Invalidation invalidation)
    {
        if (isUpdatingLayout)
            return;

        if ((invalidation & (Invalidation.Geometry | Invalidation.Layout | Invalidation.Presence | Invalidation.MiscGeometry)) != Invalidation.None)
            layoutDirty = true;

        base.OnChildInvalidated(child, invalidation);
    }

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if (!isUpdatingLayout
            && source != InvalidationSource.Child
            && (invalidation & (Invalidation.Geometry | Invalidation.Layout | Invalidation.MiscGeometry)) != Invalidation.None)
        {
            layoutDirty = true;
        }
    }

    private void ensureFlowLayout()
    {
        if (!layoutDirty)
            return;

        if (AutoSizeAxes != Axes.None && !isInAutoSizeLayout)
        {
            // Force auto-size evaluation through CompositeDrawable.ComputeDrawSize(), which invokes
            // UpdateLayoutBeforeAutoSize() with isComputingAutoSize=true before measuring child bounds.
            Invalidate(Invalidation.Geometry | Invalidation.MiscGeometry | Invalidation.DrawInfo);
            _ = DrawSize;

            if (layoutDirty)
                recomputeLayout();

            return;
        }

        recomputeLayout();
    }

    private void invalidateFlowLayout()
    {
        layoutDirty = true;

        var invalidation = Invalidation.Layout | Invalidation.DrawInfo | Invalidation.MiscGeometry;

        if (AutoSizeAxes != Axes.None)
            invalidation |= Invalidation.Geometry;

        Invalidate(invalidation);
    }

    private void recomputeLayout()
    {
        layoutDirty = false;
        LayoutRecomputeCount++;

        var children = InternalChildren;

        if (children.Count == 0)
            return;

        var maxWidth = Direction == FillDirection.Full && !AutoSizeAxes.HasFlag(Axes.X)
            ? ChildSize.X
            : float.PositiveInfinity;

        var cursorX = 0f;
        var cursorY = 0f;
        var rowHeight = 0f;
        var rowHasItem = false;

        isUpdatingLayout = true;

        try
        {
            for (var i = 0; i < children.Count; i++)
            {
                var child = children[i];

                if (!child.IsPresent)
                    continue;

                var scaledLayoutSize = child.LayoutSize * child.Scale;
                var itemWidth = MathF.Abs(scaledLayoutSize.X);
                var itemHeight = MathF.Abs(scaledLayoutSize.Y);

                switch (Direction)
                {
                    case FillDirection.Vertical:
                        child.Position = new Vector2(0f, cursorY);
                        cursorY += itemHeight + Spacing.Y;
                        break;

                    case FillDirection.Horizontal:
                        child.Position = new Vector2(cursorX, 0f);
                        cursorX += itemWidth + Spacing.X;
                        break;

                    case FillDirection.Full:
                        if (rowHasItem && cursorX + itemWidth > maxWidth + layout_epsilon)
                        {
                            cursorX = 0f;
                            cursorY += rowHeight + Spacing.Y;
                            rowHeight = 0f;
                            rowHasItem = false;
                        }

                        child.Position = new Vector2(cursorX, cursorY);
                        cursorX += itemWidth + Spacing.X;
                        rowHeight = MathF.Max(rowHeight, itemHeight);
                        rowHasItem = true;
                        break;
                }
            }
        }
        finally
        {
            isUpdatingLayout = false;
        }
    }
}

/// <summary>
/// A non-generic <see cref="FillFlowContainer{T}"/> holding arbitrary <see cref="Drawable"/> children.
/// </summary>
public class FillFlowContainer : FillFlowContainer<Drawable>
{
}
