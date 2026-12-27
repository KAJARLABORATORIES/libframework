using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Scene;

/// <summary>
/// A <see cref="DrawNode"/> representing a <see cref="CompositeDrawable"/> subtree,
/// reusing a pre-allocated child node list and applying scissor masking, analytical SDF masking,
/// and native rounded border passes on the draw thread.
/// </summary>
public class CompositeDrawNode : DrawNode
{
    private MaskingParameters analyticalMask;
    private RoundedRectParameters borderParameters;
    private EdgeEffectParameters effectiveEdgeEffect;
    private ColorInfo effectiveBorderColor;
    private Quad borderQuad;
    private Matrix3x2 edgeEffectMatrixInverse;
    private Vector2 edgeEffectSize;

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositeDrawNode"/> class bound to <paramref name="source"/>.
    /// </summary>
    public CompositeDrawNode(CompositeDrawable source)
        : base(source)
    {
    }

    /// <summary>
    /// Gets the source <see cref="CompositeDrawable"/> used exclusively during <see cref="ApplyState"/> on the update thread.
    /// </summary>
    protected new CompositeDrawable Source => (CompositeDrawable)base.Source;

    /// <summary>
    /// Gets the ordered child <see cref="DrawNode"/> snapshots rendered by this composite node.
    /// </summary>
    public IReadOnlyList<DrawNode> Children => WritableChildren;

    /// <summary>
    /// Gets a value indicating whether masking is enabled for this subtree.
    /// </summary>
    public bool Masking { get; private set; }

    /// <summary>
    /// Gets the snapshotted per-corner rounding radii captured during <see cref="ApplyState"/>.
    /// </summary>
    public CornerRadius CornerRadius { get; protected set; }

    /// <summary>
    /// Gets the snapshotted interior border thickness captured during <see cref="ApplyState"/>.
    /// </summary>
    public float BorderThickness { get; protected set; }

    /// <summary>
    /// Gets the snapshotted local border color captured during <see cref="ApplyState"/>.
    /// </summary>
    public ColorInfo BorderColor { get; protected set; } = Color4.TRANSPARENT;

    /// <summary>
    /// Gets the snapshotted anti-aliasing smoothness in screen pixels captured during <see cref="ApplyState"/>.
    /// </summary>
    public float MaskingSmoothness { get; protected set; } = 1f;

    /// <summary>
    /// Gets the snapshotted edge effect parameters captured during <see cref="ApplyState"/>.
    /// </summary>
    public EdgeEffectParameters EdgeEffect { get; protected set; } = EdgeEffectParameters.NONE;

    /// <summary>
    /// Gets a value indicating whether this composite renders an analytical edge effect pass.
    /// </summary>
    public bool HasVisibleEdgeEffect { get; protected set; }

    /// <summary>
    /// Gets a value indicating whether this composite pushes an analytical SDF mask in addition to hardware scissor clipping.
    /// </summary>
    public bool UsesAnalyticalMask { get; protected set; }

    /// <summary>
    /// Gets a value indicating whether this composite renders a native border pass.
    /// </summary>
    public bool HasVisibleBorder { get; protected set; }

    /// <summary>
    /// Gets the effective screen-space scissor rectangle applied while drawing <see cref="Children"/>.
    /// </summary>
    public RectangleI? EffectiveScissor { get; private set; }

    /// <summary>
    /// Gets the ancestor scissor rectangle restored after drawing <see cref="Children"/>.
    /// </summary>
    public RectangleI? PreviousScissor { get; private set; }

    internal List<DrawNode> WritableChildren { get; } = [];

    internal long SyncedSubTreeInvalidationID { get; set; } = -1;

    internal RectangleI? SyncedParentScissor { get; set; }

    internal bool HasSyncedParentScissor { get; set; }

    internal MaskingParameters AnalyticalMask => analyticalMask;

    internal RoundedRectParameters BorderParameters => borderParameters;

    internal ColorInfo EffectiveBorderColor => effectiveBorderColor;

    internal EdgeEffectParameters EffectiveEdgeEffect => effectiveEdgeEffect;

    internal Quad EdgeEffectQuad { get; private set; }

    internal void UpdateScissorState(bool masking, RectangleI? effectiveScissor, RectangleI? previousScissor)
    {
        Masking = masking;
        EffectiveScissor = effectiveScissor;
        PreviousScissor = previousScissor;
    }

    /// <inheritdoc />
    public override void ApplyState()
    {
        base.ApplyState();

        var composite = Source;
        CornerRadius = composite.CornerRadius;
        BorderThickness = composite.BorderThickness;
        BorderColor = composite.BorderColor;
        MaskingSmoothness = composite.MaskingSmoothness;
        EdgeEffect = composite.EdgeEffect;

        var drawSize = composite.DrawSize;
        var hasValidGeometry = DrawInfo.IsInvertible && drawSize.X > 0f && drawSize.Y > 0f;

        if (hasValidGeometry && EdgeEffect.IsVisible)
        {
            var tint = DrawColorInfo.Color.AverageColor;
            var modulatedColor = new Color4(
                EdgeEffect.Color.R * tint.R,
                EdgeEffect.Color.G * tint.G,
                EdgeEffect.Color.B * tint.B,
                EdgeEffect.Color.A * tint.A);

            effectiveEdgeEffect = EdgeEffect with { Color = modulatedColor };
            HasVisibleEdgeEffect = effectiveEdgeEffect.IsVisible;
        }
        else
        {
            effectiveEdgeEffect = EdgeEffectParameters.NONE;
            HasVisibleEdgeEffect = false;
        }

        if (HasVisibleEdgeEffect)
        {
            var padX = 0f;
            var padY = 0f;

            if (MaskingSmoothness > 0f)
            {
                var inv = DrawInfo.MatrixInverse;
                var padPixels = MaskingSmoothness + 1f;
                padX = new Vector2(inv.M11, inv.M12).Length() * padPixels;
                padY = new Vector2(inv.M21, inv.M22).Length() * padPixels;
            }

            var offset = effectiveEdgeEffect.Offset;
            var radius = effectiveEdgeEffect.Radius;
            var expandedRect = new RectangleF(
                offset.X - radius - padX,
                offset.Y - radius - padY,
                drawSize.X + ((radius + padX) * 2f),
                drawSize.Y + ((radius + padY) * 2f));

            EdgeEffectQuad = new Quad(expandedRect) * DrawInfo.Matrix;
            edgeEffectMatrixInverse = DrawInfo.MatrixInverse;
            edgeEffectSize = drawSize;
        }
        else
        {
            EdgeEffectQuad = default;
            edgeEffectMatrixInverse = default;
            edgeEffectSize = default;
        }

        effectiveBorderColor = BorderColor * DrawColorInfo.Color;
        var hasVisibleBorderAlpha = effectiveBorderColor.TopLeft.A > 0f
            || effectiveBorderColor.TopRight.A > 0f
            || effectiveBorderColor.BottomRight.A > 0f
            || effectiveBorderColor.BottomLeft.A > 0f;

        HasVisibleBorder = hasValidGeometry && BorderThickness > 0f && hasVisibleBorderAlpha;

        var matrix = DrawInfo.Matrix;
        var isAxisAligned = MathF.Abs(matrix.M12) <= 1e-5f && MathF.Abs(matrix.M21) <= 1e-5f;

        UsesAnalyticalMask = composite.Masking && hasValidGeometry && (CornerRadius.HasRounding || !isAxisAligned);

        if (UsesAnalyticalMask)
        {
            var isOpaqueBorder = HasVisibleBorder
                && effectiveBorderColor.TopLeft.A >= 1f
                && effectiveBorderColor.TopRight.A >= 1f
                && effectiveBorderColor.BottomRight.A >= 1f
                && effectiveBorderColor.BottomLeft.A >= 1f;

            var inset = isOpaqueBorder ? MathF.Min(BorderThickness * 0.5f, 1f) : 0f;
            analyticalMask = new MaskingParameters(DrawInfo.MatrixInverse, drawSize, CornerRadius, MaskingSmoothness, inset);
        }
        else
        {
            analyticalMask = default;
        }

        if (HasVisibleBorder)
        {
            var drawInfo = DrawInfo;
            borderQuad = ComputeInflatedQuad(drawSize, in drawInfo, MaskingSmoothness);
            borderParameters = new RoundedRectParameters(
                DrawInfo.MatrixInverse,
                drawSize,
                CornerRadius,
                BorderThickness,
                Color4.TRANSPARENT,
                MaskingSmoothness);
        }
        else
        {
            borderQuad = default;
            borderParameters = default;
        }
    }

    /// <inheritdoc />
    public override void Draw(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        if (HasVisibleEdgeEffect)
        {
            renderer.SetBlending(
                effectiveEdgeEffect.Type == EdgeEffectType.Glow
                    ? BlendingParameters.ADDITIVE
                    : BlendingParameters.ALPHA);
            renderer.DrawEdgeEffect(
                EdgeEffectQuad,
                edgeEffectMatrixInverse,
                edgeEffectSize,
                CornerRadius,
                in effectiveEdgeEffect,
                MaskingSmoothness);
        }

        if (WritableChildren.Count > 0)
        {
            if (Masking)
            {
                renderer.SetScissor(EffectiveScissor);
                var pushedMask = UsesAnalyticalMask;

                if (pushedMask)
                    renderer.PushMasking(in analyticalMask);

                try
                {
                    for (var i = 0; i < WritableChildren.Count; i++)
                        WritableChildren[i].Draw(renderer);
                }
                finally
                {
                    if (pushedMask)
                        renderer.PopMasking();

                    renderer.SetScissor(PreviousScissor);
                }
            }
            else
            {
                for (var i = 0; i < WritableChildren.Count; i++)
                    WritableChildren[i].Draw(renderer);
            }
        }

        if (HasVisibleBorder)
        {
            ApplyBlending(renderer);
            renderer.DrawRoundedBorder(borderQuad, in effectiveBorderColor, in borderParameters);
        }
    }

    internal static Quad ComputeInflatedQuad(Vector2 drawSize, in DrawInfo drawInfo, float smoothness)
    {
        if (smoothness <= 0f)
            return new Quad(new RectangleF(Vector2.Zero, drawSize)) * drawInfo.Matrix;

        var inv = drawInfo.MatrixInverse;
        var padPixels = smoothness + 1f;
        var padX = new Vector2(inv.M11, inv.M12).Length() * padPixels;
        var padY = new Vector2(inv.M21, inv.M22).Length() * padPixels;

        var inflatedRect = new RectangleF(-padX, -padY, drawSize.X + (padX * 2f), drawSize.Y + (padY * 2f));
        return new Quad(inflatedRect) * drawInfo.Matrix;
    }
}
