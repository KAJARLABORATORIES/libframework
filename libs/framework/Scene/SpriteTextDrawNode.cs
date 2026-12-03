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

        var drawWidth = spriteText.DrawSize.X;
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
            var shadowAlpha = ShadowColor.A * foregroundColor.A;

            if (shadowAlpha > 0f)
            {
                var shadowMatrix = Matrix3x2.CreateTranslation(ShadowOffset) * baseMatrix;
                var effectiveShadowColor = ShadowColor.WithAlpha(shadowAlpha);
                drawGlyphPass(renderer, in shadowMatrix, effectiveShadowColor);
            }
        }

        drawGlyphPass(renderer, in baseMatrix, foregroundColor);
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
}
