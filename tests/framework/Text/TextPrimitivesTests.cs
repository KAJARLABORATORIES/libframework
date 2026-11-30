using System.Numerics;
using System.Runtime.CompilerServices;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Tests.Text;

public sealed class TextPrimitivesTests
{
    [Fact]
    public void FontUsageDefaultsEqualityAndWithWorkAsExpected()
    {
        FontUsage uninitialized = default;

        Assert.Equal(FontUsage.DEFAULT_FAMILY, uninitialized.Family);
        Assert.Equal(FontUsage.DEFAULT_SIZE, uninitialized.Size);
        Assert.Null(uninitialized.Weight);
        Assert.False(uninitialized.Italic);
        Assert.False(uninitialized.FixedWidth);
        Assert.Equal(FontUsage.DEFAULT, uninitialized);
        Assert.Equal(FontUsage.DEFAULT.GetHashCode(), uninitialized.GetHashCode());

        var custom = new FontUsage("  Inter  ", 24f, " SemiBold ", italic: true, fixedWidth: true);
        var differentCase = new FontUsage("inter", 24f, "semibold", italic: true, fixedWidth: true);

        Assert.Equal("Inter", custom.Family);
        Assert.Equal(24f, custom.Size);
        Assert.Equal("SemiBold", custom.Weight);
        Assert.True(custom.Italic);
        Assert.True(custom.FixedWidth);
        Assert.Equal(custom, differentCase);
        Assert.Equal(custom.GetHashCode(), differentCase.GetHashCode());
        Assert.Equal("Inter SemiBold Italic FixedWidth 24", custom.ToString());

        var resized = custom.With(size: 32f);
        Assert.Equal("Inter", resized.Family);
        Assert.Equal(32f, resized.Size);
        Assert.Equal("SemiBold", resized.Weight);
        Assert.True(resized.Italic);
        Assert.True(resized.FixedWidth);

        var clearedWeight = custom.With(weight: string.Empty, italic: false, fixedWidth: false);
        Assert.Null(clearedWeight.Weight);
        Assert.False(clearedWeight.Italic);
        Assert.False(clearedWeight.FixedWidth);
        Assert.NotEqual(custom, clearedWeight);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void FontUsageRejectsBlankFamily(string family)
        => Assert.Throws<ArgumentException>(() => new FontUsage(family, 16f));

    [Fact]
    public void FontUsageRejectsNullFamily()
        => Assert.Throws<ArgumentNullException>(() => new FontUsage(null!, 16f));

    [Theory]
    [InlineData(0f)]
    [InlineData(-12f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void FontUsageRejectsInvalidSize(float size)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new FontUsage("Inter", size));

    [Fact]
    public void FontMetricsValidatesStoresAndIsUnmanaged()
    {
        var a = new FontMetrics(0.95f, -0.25f, 1.2f, -0.1f, 0.05f);
        var zeroNormalized = new FontMetrics(0.95f, -0f, 1.2f, -0f, -0f);

        Assert.Equal(0.95f, a.Ascender);
        Assert.Equal(-0.25f, a.Descender);
        Assert.Equal(1.2f, a.LineHeight);
        Assert.Equal(-0.1f, a.UnderlinePosition);
        Assert.Equal(0.05f, a.UnderlineThickness);
        Assert.Equal(new FontMetrics(0.95f, 0f, 1.2f, 0f, 0f), zeroNormalized);
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<FontMetrics>());
        Assert.Equal(20, Unsafe.SizeOf<FontMetrics>());
    }

    [Theory]
    [InlineData(0f, -0.2f, 1.2f, 0f, 0f)]
    [InlineData(-0.5f, -0.2f, 1.2f, 0f, 0f)]
    [InlineData(float.NaN, -0.2f, 1.2f, 0f, 0f)]
    [InlineData(0.9f, 0.1f, 1.2f, 0f, 0f)]
    [InlineData(0.9f, float.NegativeInfinity, 1.2f, 0f, 0f)]
    [InlineData(0.9f, -0.2f, 0f, 0f, 0f)]
    [InlineData(0.9f, -0.2f, -1f, 0f, 0f)]
    [InlineData(0.9f, -0.2f, 1.2f, float.NaN, 0f)]
    [InlineData(0.9f, -0.2f, 1.2f, 0f, -0.01f)]
    [InlineData(0.9f, -0.2f, 1.2f, 0f, float.PositiveInfinity)]
    public void FontMetricsRejectsInvalidArguments(
        float ascender,
        float descender,
        float lineHeight,
        float underlinePosition,
        float underlineThickness)
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FontMetrics(ascender, descender, lineHeight, underlinePosition, underlineThickness));

    [Fact]
    public void GlyphMetricsValidatesEqualityVisualBoundsAndIsUnmanaged()
    {
        var uv = new RectangleF(0.1f, 0.2f, 0.3f, 0.4f);
        var a = new GlyphMetrics(uv, new Vector2(0.05f, -0.7f), new Vector2(0.6f, 0.7f), 0.65f, pageIndex: 1);
        var b = new GlyphMetrics(uv, new Vector2(0.05f, -0.7f), new Vector2(0.6f, 0.7f), 0.65f, pageIndex: 1);
        var whitespace = new GlyphMetrics(RectangleF.EMPTY, new Vector2(-0f, -0f), new Vector2(-0f, -0f), 0.25f);

        Assert.True(a.HasVisualBounds);
        Assert.False(whitespace.HasVisualBounds);
        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.False(a != b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a.Equals((object)b));
        Assert.False(a.Equals("not-glyph"));
        Assert.NotEqual(a, whitespace);
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<GlyphMetrics>());
        Assert.Equal(40, Unsafe.SizeOf<GlyphMetrics>());
    }

    [Fact]
    public void GlyphMetricsRejectsInvalidArguments()
    {
        var validUv = new RectangleF(0f, 0f, 0.5f, 0.5f);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(new RectangleF(0f, 0f, -0.1f, 0.5f), Vector2.Zero, Vector2.One, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(new RectangleF(float.NaN, 0f, 0.1f, 0.5f), Vector2.Zero, Vector2.One, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(validUv, new Vector2(float.PositiveInfinity, 0f), Vector2.One, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(validUv, Vector2.Zero, new Vector2(-0.1f, 0.5f), 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(validUv, Vector2.Zero, Vector2.One, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GlyphMetrics(validUv, Vector2.Zero, Vector2.One, 0.5f, pageIndex: -1));
    }

    [Fact]
    public void ResolvedGlyphValidatesKindAndMsdfParameters()
    {
        using var renderer = new NullRenderer(320, 240);
        using var texA = renderer.CreateTexture(64, 64);
        using var texB = renderer.CreateTexture(64, 64);

        var metrics = new GlyphMetrics(new RectangleF(0f, 0f, 0.5f, 0.5f), Vector2.Zero, new Vector2(0.5f, 0.7f), 0.6f);
        var msdfParams = new MsdfRenderParameters(4f, 64, 64);

        var msdfGlyph = new ResolvedGlyph(metrics, texA, GlyphAtlasKind.Msdf, msdfParams);
        var sameMsdfGlyph = new ResolvedGlyph(metrics, texA, GlyphAtlasKind.Msdf, msdfParams);
        var diffTexGlyph = new ResolvedGlyph(metrics, texB, GlyphAtlasKind.Msdf, msdfParams);
        var whitespaceGlyph = new ResolvedGlyph(
            new GlyphMetrics(RectangleF.EMPTY, Vector2.Zero, Vector2.Zero, 0.25f),
            texture: null,
            GlyphAtlasKind.Msdf);
        var rasterGlyph = new ResolvedGlyph(metrics, texA, GlyphAtlasKind.Rasterized);

        Assert.Equal(msdfGlyph, sameMsdfGlyph);
        Assert.True(msdfGlyph == sameMsdfGlyph);
        Assert.False(msdfGlyph != sameMsdfGlyph);
        Assert.Equal(msdfGlyph.GetHashCode(), sameMsdfGlyph.GetHashCode());
        Assert.True(msdfGlyph.Equals((object)sameMsdfGlyph));
        Assert.NotEqual(msdfGlyph, diffTexGlyph);
        Assert.Null(whitespaceGlyph.Texture);
        Assert.Equal(GlyphAtlasKind.Rasterized, rasterGlyph.Kind);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ResolvedGlyph(metrics, texA, (GlyphAtlasKind)99));
        Assert.Throws<ArgumentException>(() =>
            new ResolvedGlyph(metrics, texA, GlyphAtlasKind.Msdf, default));
    }
}
