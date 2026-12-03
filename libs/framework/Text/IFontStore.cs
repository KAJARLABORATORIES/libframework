using System.Text;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Read-only font store resolving <see cref="FontUsage"/> requests to font atlases, glyphs across fallback chains,
/// and pairwise kerning adjustments.
/// </summary>
public interface IFontStore
{
    /// <summary>
    /// Resolves the best matching <see cref="IFontAtlas"/> for <paramref name="font"/>, consulting the requested
    /// family, configured fallback chain, and default family in order.
    /// </summary>
    /// <param name="font">The requested font usage.</param>
    /// <returns>
    /// A resolved <see cref="IFontAtlas"/>, or <see langword="null"/> if no matching or fallback font atlas is
    /// registered.
    /// </returns>
    IFontAtlas? GetAtlas(FontUsage font);

    /// <summary>
    /// Attempts to resolve <paramref name="codepoint"/> for <paramref name="font"/> by querying the primary font face,
    /// configured fallback chain, default family, and finally the first available <c>.notdef</c> fallback glyph.
    /// </summary>
    /// <param name="font">The requested font usage (including target size).</param>
    /// <param name="codepoint">The Unicode scalar value to resolve.</param>
    /// <param name="glyph">When this method returns <see langword="true"/>, the resolved glyph.</param>
    /// <returns>
    /// <see langword="true"/> if a matching glyph or fallback glyph was resolved; otherwise, <see langword="false"/>.
    /// </returns>
    bool TryGetGlyph(FontUsage font, Rune codepoint, out ResolvedGlyph glyph);

    /// <summary>
    /// Returns the horizontal pairwise kerning adjustment between <paramref name="left"/> and
    /// <paramref name="right"/> in em units for <paramref name="font"/>, or <c>0</c> if unavailable.
    /// </summary>
    /// <param name="font">The font usage identifying the target face.</param>
    /// <param name="left">The preceding Unicode scalar value.</param>
    /// <param name="right">The following Unicode scalar value.</param>
    /// <returns>The horizontal kerning adjustment in em units.</returns>
    float GetKerning(FontUsage font, Rune left, Rune right);
}
