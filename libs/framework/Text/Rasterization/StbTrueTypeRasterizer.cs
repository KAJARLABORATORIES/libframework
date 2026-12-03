using System.Text;
using StbTrueTypeNext;

namespace kajarlabs.Framework.Text.Rasterization;

/// <summary>
/// Internal <see cref="IFontRasterizer"/> backed by <c>StbTrueTypeNext</c> supporting TrueType (<c>.ttf</c>) and
/// CFF OpenType (<c>.otf</c>) font files with em-normalized metrics and zero-allocation kerning queries.
/// </summary>
internal sealed class StbTrueTypeRasterizer : IFontRasterizer
{
    public const int MAX_FONT_BYTES = 64 * 1024 * 1024;

    private const int replacement_character_codepoint = 0xFFFD;

    private readonly STBFont font;
    private readonly float scale1Em;

    private StbTrueTypeRasterizer(
        STBFont font,
        float scale1Em,
        FontMetrics metrics,
        bool hasFallbackGlyph,
        int fallbackGlyphIndex)
    {
        this.font = font;
        this.scale1Em = scale1Em;
        Metrics = metrics;
        HasFallbackGlyph = hasFallbackGlyph;
        FallbackGlyphIndex = fallbackGlyphIndex;
    }

    public FontMetrics Metrics { get; }

    public bool HasFallbackGlyph { get; }

    public int FallbackGlyphIndex { get; }

    public static StbTrueTypeRasterizer Create(ReadOnlySpan<byte> fontData)
    {
        if (fontData.IsEmpty)
            throw new InvalidDataException("Font data is empty.");

        if (fontData.Length > MAX_FONT_BYTES)
        {
            throw new InvalidDataException(
                $"Font data size {fontData.Length} exceeds maximum allowed size of {MAX_FONT_BYTES} bytes.");
        }

        return CreateOwned(fontData.ToArray());
    }

    public static StbTrueTypeRasterizer CreateOwned(byte[] fontData)
    {
        ArgumentNullException.ThrowIfNull(fontData);

        if (fontData.Length == 0)
            throw new InvalidDataException("Font data is empty.");

        if (fontData.Length > MAX_FONT_BYTES)
        {
            throw new InvalidDataException(
                $"Font data size {fontData.Length} exceeds maximum allowed size of {MAX_FONT_BYTES} bytes.");
        }

        int offset;

        try
        {
            offset = STBFontCollection.GetFontOffsetForIndex(fontData, 0);
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            throw new InvalidDataException("Failed to inspect TrueType/OpenType font header.", ex);
        }

        if (offset < 0)
            throw new InvalidDataException("Font data is not a recognized TrueType or OpenType font.");

        STBFont stbFont;

        try
        {
            stbFont = new STBFont(fontData, offset);
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            throw new InvalidDataException("Failed to parse TrueType/OpenType font tables.", ex);
        }

        float scale1Em;
        int ascent;
        int descent;
        int lineGap;

        try
        {
            scale1Em = stbFont.ScaleForMappingEmToPixels(1f);
            stbFont.GetFontVMetrics(out ascent, out descent, out lineGap);
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            throw new InvalidDataException("Failed to read vertical metrics from TrueType/OpenType font.", ex);
        }

        if (!float.IsFinite(scale1Em) || scale1Em <= 0f)
            throw new InvalidDataException("Font has an invalid units-per-em value.");

        var normalizedAscender = ascent * scale1Em;
        var normalizedDescender = descent * scale1Em;
        var rawLineHeight = ((long)ascent - descent + lineGap) * scale1Em;

        if (!float.IsFinite(rawLineHeight) || rawLineHeight <= 0f)
            rawLineHeight = ((long)ascent - descent) * scale1Em;

        if (!float.IsFinite(normalizedAscender) || normalizedAscender <= 0f
            || !float.IsFinite(normalizedDescender) || normalizedDescender > 0f
            || !float.IsFinite(rawLineHeight) || rawLineHeight <= 0f)
        {
            throw new InvalidDataException(
                $"Font vertical metrics (ascent={ascent}, descent={descent}, lineGap={lineGap}) are invalid.");
        }

        var metrics = new FontMetrics(normalizedAscender, normalizedDescender, rawLineHeight);
        var (hasFallback, fallbackIndex) = resolveFallbackGlyph(stbFont);

        return new StbTrueTypeRasterizer(stbFont, scale1Em, metrics, hasFallback, fallbackIndex);
    }

    public bool TryFindGlyphIndex(Rune codepoint, out int glyphIndex)
    {
        try
        {
            var index = font.FindGlyphIndex(codepoint.Value);

            if (index > 0)
            {
                glyphIndex = index;
                return true;
            }
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            // Malformed cmap entries fail cleanly as missing glyphs rather than crashing the host.
        }

        glyphIndex = 0;
        return false;
    }

    public RasterizedGlyphData MeasureGlyph(int glyphIndex, int pixelSize)
    {
        var scale = font.ScaleForMappingEmToPixels(pixelSize);
        font.GetGlyphHMetrics(glyphIndex, out var advanceWidth, out _);
        var xAdvance = advanceWidth * scale1Em;

        if (!float.IsFinite(xAdvance))
            xAdvance = 0f;

        var box = font.GetGlyphBoxInPixels(glyphIndex, scale, scale, 0f, 0f);

        if (box is { Width: > 0, Height: > 0 } rect)
            return new RasterizedGlyphData(glyphIndex, rect.Width, rect.Height, rect.X0, rect.Y0, xAdvance);

        return new RasterizedGlyphData(glyphIndex, 0, 0, 0, 0, xAdvance);
    }

    public bool TryRasterizeGlyph(int glyphIndex, int pixelSize, byte[] destination, int stride)
    {
        var scale = font.ScaleForMappingEmToPixels(pixelSize);
        var bitmap = font.DrawGlyphOnBitmap(
            glyphIndex,
            destination,
            offset: 0,
            out_stride: stride,
            scale_x: scale,
            scale_y: scale,
            shift_x: 0f,
            shift_y: 0f,
            prefilter_x: 0,
            prefilter_y: 0,
            rasterizerVersion: STBRasterizerVersion.V2);

        return bitmap is not null;
    }

    public float GetKerning(Rune left, Rune right)
    {
        var leftIndex = font.FindGlyphIndex(left.Value);

        if (leftIndex <= 0)
            return 0f;

        var rightIndex = font.FindGlyphIndex(right.Value);

        if (rightIndex <= 0)
            return 0f;

        var kernUnits = font.GetGlyphKernAdvance(leftIndex, rightIndex);
        return kernUnits == 0 ? 0f : kernUnits * scale1Em;
    }

    public void Dispose()
    {
    }

    private static (bool HasFallback, int GlyphIndex) resolveFallbackGlyph(STBFont font)
    {
        try
        {
            var notdefBox = font.GetGlyphBoxInFontUnits(0);
            font.GetGlyphHMetrics(0, out var notdefAdvance, out _);

            if ((notdefBox is { Width: > 0, Height: > 0 }) || notdefAdvance > 0)
                return (true, 0);
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            // Fall through to U+FFFD lookup.
        }

        try
        {
            var replacementIndex = font.FindGlyphIndex(replacement_character_codepoint);

            if (replacementIndex > 0)
                return (true, replacementIndex);
        }
        catch (Exception ex) when (isFontParseFailure(ex))
        {
            // No usable fallback glyph available.
        }

        return (false, 0);
    }

    private static bool isFontParseFailure(Exception ex)
        => ex is not OutOfMemoryException
            and not InvalidDataException;
}
