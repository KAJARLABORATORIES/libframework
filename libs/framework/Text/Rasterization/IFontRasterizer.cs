using System.Text;

namespace kajarlabs.Framework.Text.Rasterization;

/// <summary>
/// Internal abstraction isolating TrueType/OpenType font parsing, metric measurement, kerning queries, and 1bpp
/// alpha-coverage glyph rasterization from third-party libraries.
/// </summary>
internal interface IFontRasterizer : IDisposable
{
    /// <summary>
    /// Gets the em-normalized vertical typographic metrics for this font face.
    /// </summary>
    FontMetrics Metrics { get; }

    /// <summary>
    /// Gets a value indicating whether this font provides a usable fallback glyph (such as <c>.notdef</c> or
    /// <c>U+FFFD</c>).
    /// </summary>
    bool HasFallbackGlyph { get; }

    /// <summary>
    /// Gets the font-specific glyph index of the fallback glyph when <see cref="HasFallbackGlyph"/> is
    /// <see langword="true"/>.
    /// </summary>
    int FallbackGlyphIndex { get; }

    /// <summary>
    /// Resolves a Unicode scalar value to its font-specific glyph index.
    /// </summary>
    bool TryFindGlyphIndex(Rune codepoint, out int glyphIndex);

    /// <summary>
    /// Measures a glyph's bitmap bounding box at <paramref name="pixelSize"/> and its em-normalized advance width.
    /// </summary>
    RasterizedGlyphData MeasureGlyph(int glyphIndex, int pixelSize);

    /// <summary>
    /// Rasterizes <paramref name="glyphIndex"/> at <paramref name="pixelSize"/> into a caller-owned 1bpp coverage
    /// buffer with row stride <paramref name="stride"/>.
    /// </summary>
    bool TryRasterizeGlyph(int glyphIndex, int pixelSize, byte[] destination, int stride);

    /// <summary>
    /// Returns the horizontal pairwise kerning adjustment between <paramref name="left"/> and
    /// <paramref name="right"/> in em units.
    /// </summary>
    float GetKerning(Rune left, Rune right);
}
