namespace kajarlabs.Framework.Text;

/// <summary>
/// Identifies how glyphs stored in an <see cref="IFontAtlas"/> are encoded and should be rendered.
/// </summary>
public enum GlyphAtlasKind
{
    /// <summary>
    /// Pre-rasterized RGBA8 alpha-coverage bitmap glyphs rendered with the standard 2D sprite shader.
    /// </summary>
    Rasterized = 0,

    /// <summary>
    /// Multi-channel signed distance field (MSDF or MTSDF) glyphs rendered with the built-in MSDF fragment shader.
    /// </summary>
    Msdf = 1,
}
