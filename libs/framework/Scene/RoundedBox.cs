using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Scene;

/// <summary>
/// A lightweight rounded rectangular <see cref="Drawable"/> rendered directly via the analytical SDF shader,
/// supporting uniform and per-corner <see cref="CornerRadius"/>, fill gradients (<see cref="Drawable.Color"/>),
/// and optional interior borders in a single draw call (or two draw calls when <see cref="BorderColor"/> is a gradient).
/// </summary>
public class RoundedBox : Drawable
{
    /// <summary>
    /// Gets or sets the per-corner rounding radii in local units.
    /// Radii exceeding available dimensions are proportionally clamped without overlapping arcs.
    /// </summary>
    public CornerRadius CornerRadius
    {
        get => field;
        set
        {
            value.ValidateNonNegativeFinite(nameof(value));

            if (field == value)
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    } = CornerRadius.ZERO;

    /// <summary>
    /// Gets or sets the interior border thickness in local units.
    /// </summary>
    public float BorderThickness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "BorderThickness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    }

    /// <summary>
    /// Gets or sets the interior border tint color (solid or per-corner gradient), modulated by inherited ancestor color and <see cref="Drawable.Alpha"/>
    /// independently of this box's fill <see cref="Drawable.Color"/>. Defaults to <see cref="Color4.TRANSPARENT"/>.
    /// </summary>
    public ColorInfo BorderColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    } = Color4.TRANSPARENT;

    /// <summary>
    /// Gets or sets the screen-space anti-aliasing feather width in pixels.
    /// Defaults to <c>1</c>; set to <c>0</c> for hard edges.
    /// </summary>
    public float Smoothness
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Smoothness must be finite and non-negative.");

            if (field.Equals(value))
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    } = 1f;

    /// <inheritdoc />
    public override bool ReceivePositionalInputAt(Vector2 screenSpacePosition)
    {
        if (!TryToLocalSpace(screenSpacePosition, out var localPosition))
            return false;

        if (!DrawRectangle.Contains(localPosition))
            return false;

        if (CornerRadius.HasRounding)
            return CornerRadius.ContainsLocal(localPosition, DrawSize);

        return true;
    }

    /// <inheritdoc />
    protected override DrawNode? CreateDrawNode() => new RoundedBoxDrawNode(this);

    /// <summary>
    /// A <see cref="DrawNode"/> rendering a <see cref="RoundedBox"/> via <see cref="IRenderer.DrawRoundedRect(Quad, in ColorInfo, in RoundedRectParameters)"/>.
    /// </summary>
    public class RoundedBoxDrawNode : DrawNode
    {
        private Quad shapeQuad;
        private ColorInfo effectiveFillColor;
        private ColorInfo effectiveBorderColor;
        private RoundedRectParameters fillParameters;
        private RoundedRectParameters gradientBorderParameters;
        private bool canDraw;
        private bool hasSeparateGradientBorder;

        /// <summary>
        /// Initializes a new instance of the <see cref="RoundedBoxDrawNode"/> class bound to <paramref name="source"/>.
        /// </summary>
        public RoundedBoxDrawNode(RoundedBox source)
            : base(source)
        {
        }

        /// <summary>
        /// Gets the source <see cref="RoundedBox"/> used exclusively during <see cref="ApplyState"/> on the update thread.
        /// </summary>
        protected new RoundedBox Source => (RoundedBox)base.Source;

        /// <summary>
        /// Gets the snapshotted per-corner rounding radii captured during <see cref="ApplyState"/>.
        /// </summary>
        public CornerRadius CornerRadius { get; protected set; }

        /// <summary>
        /// Gets the snapshotted border thickness captured during <see cref="ApplyState"/>.
        /// </summary>
        public float BorderThickness { get; protected set; }

        /// <summary>
        /// Gets the snapshotted local border color captured during <see cref="ApplyState"/>.
        /// </summary>
        public ColorInfo BorderColor { get; protected set; } = Color4.TRANSPARENT;

        /// <summary>
        /// Gets the snapshotted anti-aliasing smoothness in screen pixels captured during <see cref="ApplyState"/>.
        /// </summary>
        public float Smoothness { get; protected set; } = 1f;

        /// <inheritdoc />
        public override void ApplyState()
        {
            base.ApplyState();

            var roundedBox = Source;
            CornerRadius = roundedBox.CornerRadius;
            BorderThickness = roundedBox.BorderThickness;
            BorderColor = roundedBox.BorderColor;
            Smoothness = roundedBox.Smoothness;

            var drawSize = roundedBox.DrawSize;
            canDraw = DrawInfo.IsInvertible && drawSize.X > 0f && drawSize.Y > 0f;

            if (!canDraw)
            {
                hasSeparateGradientBorder = false;
                return;
            }

            var drawInfo = DrawInfo;
            shapeQuad = CompositeDrawNode.ComputeInflatedQuad(drawSize, in drawInfo, Smoothness);
            effectiveFillColor = DrawColorInfo.Color;
            effectiveBorderColor = roundedBox.ComputeInheritedColor(BorderColor);

            var hasVisibleBorder = BorderThickness > 0f
                && (effectiveBorderColor.TopLeft.A > 0f
                    || effectiveBorderColor.TopRight.A > 0f
                    || effectiveBorderColor.BottomRight.A > 0f
                    || effectiveBorderColor.BottomLeft.A > 0f);

            if (hasVisibleBorder && !effectiveBorderColor.HasSingleColor)
            {
                hasSeparateGradientBorder = true;
                fillParameters = new RoundedRectParameters(
                    DrawInfo.MatrixInverse,
                    drawSize,
                    CornerRadius,
                    borderThickness: 0f,
                    borderColor: Color4.TRANSPARENT,
                    smoothness: Smoothness);
                gradientBorderParameters = new RoundedRectParameters(
                    DrawInfo.MatrixInverse,
                    drawSize,
                    CornerRadius,
                    BorderThickness,
                    Color4.TRANSPARENT,
                    Smoothness);
            }
            else
            {
                hasSeparateGradientBorder = false;
                fillParameters = new RoundedRectParameters(
                    DrawInfo.MatrixInverse,
                    drawSize,
                    CornerRadius,
                    hasVisibleBorder ? BorderThickness : 0f,
                    hasVisibleBorder ? effectiveBorderColor.TopLeft : Color4.TRANSPARENT,
                    Smoothness);
                gradientBorderParameters = default;
            }
        }

        /// <inheritdoc />
        public override void Draw(IRenderer renderer)
        {
            ArgumentNullException.ThrowIfNull(renderer);

            if (!canDraw)
                return;

            ApplyBlending(renderer);
            renderer.DrawRoundedRect(shapeQuad, in effectiveFillColor, in fillParameters);

            if (hasSeparateGradientBorder)
                renderer.DrawRoundedBorder(shapeQuad, in effectiveBorderColor, in gradientBorderParameters);
        }
    }
}
