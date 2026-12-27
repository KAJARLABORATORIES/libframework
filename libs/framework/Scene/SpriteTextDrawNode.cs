using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Scene;

/// <summary>
/// A triple-buffered <see cref="DrawNode"/> that snapshots positioned <see cref="TextBuilderGlyph"/> entries from a
/// <see cref="SpriteText"/> incrementally by layout version and renders all glyphs per atlas in a batched draw call.
/// </summary>
public class SpriteTextDrawNode : DrawNode
{
    private TextBuilderGlyph[] glyphs = [];
    private int glyphCount;
    private long lastLayoutVersion = -1;
    private float horizontalBlockOffset;
    private Vector2 drawSize;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteTextDrawNode"/> class bound to <paramref name="source"/>.
    /// </summary>
    public SpriteTextDrawNode(SpriteText source)
        : base(source)
    {
    }

    /// <summary>
    /// Gets the snapshotted visual glyphs captured during <see cref="ApplyState"/>.
    /// </summary>
    public ReadOnlySpan<TextBuilderGlyph> Glyphs => glyphs.AsSpan(0, glyphCount);

    /// <summary>
    /// Gets a value indicating whether the snapshotted draw node renders a drop shadow pass.
    /// </summary>
    public bool Shadow { get; protected set; }

    /// <summary>
    /// Gets the snapshotted drop shadow tint color.
    /// </summary>
    public Color4 ShadowColor { get; protected set; }

    /// <summary>
    /// Gets the snapshotted drop shadow offset in local coordinate units.
    /// </summary>
    public Vector2 ShadowOffset { get; protected set; }

    /// <summary>
    /// Gets the source <see cref="SpriteText"/> used exclusively during <see cref="ApplyState"/> on the update thread.
    /// </summary>
    protected new SpriteText Source => (SpriteText)base.Source;

    internal int GlyphCopyCount { get; private set; }

    /// <inheritdoc />
    public override void ApplyState()
    {
        base.ApplyState();

        var spriteText = Source;
        var sourceGlyphs = spriteText.EnsureLayoutForDrawNode(out var sourceLayoutVersion, out var textBounds);

        if (lastLayoutVersion != sourceLayoutVersion)
        {
            if (glyphs.Length < sourceGlyphs.Length)
            {
                var nextCapacity = Math.Max(sourceGlyphs.Length, Math.Max(32, glyphs.Length * 2));
                glyphs = new TextBuilderGlyph[nextCapacity];
            }

            sourceGlyphs.CopyTo(glyphs);
            glyphCount = sourceGlyphs.Length;
            lastLayoutVersion = sourceLayoutVersion;
            GlyphCopyCount++;
        }

        Shadow = spriteText.Shadow;
        ShadowColor = spriteText.ShadowColor;
        ShadowOffset = spriteText.ShadowOffset;

        drawSize = spriteText.DrawSize;
        var drawWidth = drawSize.X;
        horizontalBlockOffset = spriteText.TextAlignment switch
        {
            TextAlignment.Centre when drawWidth > textBounds.X => (drawWidth - textBounds.X) * 0.5f,
            TextAlignment.Right when drawWidth > textBounds.X => drawWidth - textBounds.X,
            _ => 0f,
        };
    }

    /// <inheritdoc />
    public override void Draw(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        if (glyphCount == 0)
            return;

        ApplyBlending(renderer);
        renderer.SetSampler(TextureSamplerParameters.LINEAR_CLAMP);

        var baseMatrix = horizontalBlockOffset != 0f
            ? Matrix3x2.CreateTranslation(horizontalBlockOffset, 0f) * DrawInfo.Matrix
            : DrawInfo.Matrix;

        var foregroundColor = DrawColorInfo.Color;

        if (Shadow)
        {
            if (foregroundColor.HasSingleColor)
            {
                var shadowAlpha = ShadowColor.A * foregroundColor.TopLeft.A;

                if (shadowAlpha > 0f)
                {
                    var shadowMatrix = Matrix3x2.CreateTranslation(ShadowOffset) * baseMatrix;
                    var effectiveShadowColor = ShadowColor.WithAlpha(shadowAlpha);
                    drawGlyphPass(renderer, in shadowMatrix, effectiveShadowColor);
                }
            }
            else
            {
                var shadowColor = new ColorInfo(
                    ShadowColor.WithAlpha(ShadowColor.A * foregroundColor.TopLeft.A),
                    ShadowColor.WithAlpha(ShadowColor.A * foregroundColor.TopRight.A),
                    ShadowColor.WithAlpha(ShadowColor.A * foregroundColor.BottomRight.A),
                    ShadowColor.WithAlpha(ShadowColor.A * foregroundColor.BottomLeft.A));

                if (shadowColor.TopLeft.A > 0f
                    || shadowColor.TopRight.A > 0f
                    || shadowColor.BottomRight.A > 0f
                    || shadowColor.BottomLeft.A > 0f)
                {
                    var shadowMatrix = Matrix3x2.CreateTranslation(ShadowOffset) * baseMatrix;
                    drawGlyphPass(renderer, in shadowMatrix, in shadowColor);
                }
            }
        }

        if (foregroundColor.HasSingleColor)
            drawGlyphPass(renderer, in baseMatrix, foregroundColor.TopLeft);
        else
            drawGlyphPass(renderer, in baseMatrix, in foregroundColor);
    }

    private void drawGlyphPass(IRenderer renderer, in Matrix3x2 matrix, Color4 color)
    {
        for (var i = 0; i < glyphCount; i++)
        {
            ref readonly var glyph = ref glyphs[i];
            var quad = new Quad(glyph.DrawRectangle) * matrix;

            if (glyph.AtlasKind == GlyphAtlasKind.Msdf)
            {
                var msdfParameters = glyph.MsdfParameters;
                renderer.DrawMsdfQuad(glyph.Texture, quad, glyph.TextureCoords, color, in msdfParameters);
            }
            else
            {
                renderer.DrawQuad(glyph.Texture, quad, glyph.TextureCoords, color);
            }
        }
    }

    private void drawGlyphPass(IRenderer renderer, in Matrix3x2 matrix, in ColorInfo color)
    {
        var hasValidBounds = drawSize.X > 0f && drawSize.Y > 0f;
        var invSize = hasValidBounds ? new Vector2(1f / drawSize.X, 1f / drawSize.Y) : Vector2.Zero;

        for (var i = 0; i < glyphCount; i++)
        {
            ref readonly var glyph = ref glyphs[i];
            var rect = glyph.DrawRectangle;
            var quad = new Quad(rect) * matrix;

            ColorInfo glyphColor;

            if (hasValidBounds)
            {
                var left = (rect.Left + horizontalBlockOffset) * invSize.X;
                var right = (rect.Right + horizontalBlockOffset) * invSize.X;
                var top = rect.Top * invSize.Y;
                var bottom = rect.Bottom * invSize.Y;

                glyphColor = new ColorInfo(
                    color.Interpolate(new Vector2(left, top)),
                    color.Interpolate(new Vector2(right, top)),
                    color.Interpolate(new Vector2(right, bottom)),
                    color.Interpolate(new Vector2(left, bottom)));
            }
            else
            {
                glyphColor = color;
            }

            if (glyph.AtlasKind == GlyphAtlasKind.Msdf)
            {
                var msdfParameters = glyph.MsdfParameters;
                renderer.DrawMsdfQuad(glyph.Texture, quad, glyph.TextureCoords, in glyphColor, in msdfParameters);
            }
            else
            {
                renderer.DrawQuad(glyph.Texture, quad, glyph.TextureCoords, in glyphColor);
            }
        }
    }
}
