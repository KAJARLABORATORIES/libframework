using System.Text;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Represents a font face atlas providing em-normalized vertical metrics, <see cref="Rune"/>-safe glyph resolution,
/// fallback glyph lookup, and zero-allocation pairwise kerning queries.
/// </summary>
public interface IFontAtlas : IDisposable
{
    /// <summary>
    /// Gets the encoding and rendering mode of glyphs in this atlas.
    /// </summary>
    GlyphAtlasKind Kind { get; }

    /// <summary>
    /// Gets the em-normalized vertical typographic metrics for this font face.
    /// </summary>
    FontMetrics Metrics { get; }

    /// <summary>
    /// Attempts to resolve the glyph corresponding to <paramref name="codepoint"/> for rendering at
    /// <paramref name="fontSize"/>.
    /// </summary>
    /// <param name="codepoint">The Unicode scalar value to look up.</param>
    /// <param name="fontSize">The target font size in local units. Must be finite and positive.</param>
    /// <param name="glyph">When this method returns <see langword="true"/>, the resolved glyph.</param>
    /// <returns><see langword="true"/> if the glyph exists in this atlas; otherwise, <see langword="false"/>.</returns>
    bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph);

    /// <summary>
    /// Attempts to resolve this atlas's fallback glyph (such as <c>.notdef</c> or <c>U+FFFD</c>) for rendering at
    /// <paramref name="fontSize"/>.
    /// </summary>
    /// <param name="fontSize">The target font size in local units. Must be finite and positive.</param>
    /// <param name="glyph">When this method returns <see langword="true"/>, the resolved fallback glyph.</param>
    /// <returns><see langword="true"/> if this atlas provides a fallback glyph; otherwise, <see langword="false"/>.</returns>
    bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph);

    /// <summary>
    /// Returns the pairwise horizontal kerning adjustment between <paramref name="left"/> and <paramref name="right"/>
    /// in em units, or <c>0</c> if no kerning pair is defined.
    /// </summary>
    /// <param name="left">The preceding Unicode scalar value.</param>
    /// <param name="right">The following Unicode scalar value.</param>
    /// <returns>The horizontal kerning adjustment in em units.</returns>
    float GetKerning(Rune left, Rune right);
}
