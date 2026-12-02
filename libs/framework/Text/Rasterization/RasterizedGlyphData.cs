namespace kajarlabs.Framework.Text.Rasterization;

/// <summary>
/// Describes the pixel bounding box and em-normalized horizontal advance of a single glyph measured at a target pixel
/// size prior to rasterization and atlas packing.
/// </summary>
internal readonly struct RasterizedGlyphData
{
    public RasterizedGlyphData(
        int glyphIndex,
        int bitmapWidth,
        int bitmapHeight,
        int offsetX,
        int offsetY,
        float xAdvance)
    {
        GlyphIndex = glyphIndex;
        BitmapWidth = bitmapWidth;
        BitmapHeight = bitmapHeight;
        OffsetX = offsetX;
        OffsetY = offsetY;
        XAdvance = xAdvance;
    }

    public int GlyphIndex { get; }

    public int BitmapWidth { get; }

    public int BitmapHeight { get; }

    public int OffsetX { get; }

    public int OffsetY { get; }

    public float XAdvance { get; }

    public bool HasVisualBitmap => BitmapWidth > 0 && BitmapHeight > 0;
}
