using System.Numerics;
using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Tests.Text;

public sealed class TextBuilderTests
{
    [Fact]
    public void EmptyTextAndMissingStoreProduceEmptyLayout()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store);

        builder.Build(ReadOnlySpan<char>.Empty);
        Assert.Equal(0, builder.Glyphs.Length);
        Assert.Equal(Vector2.Zero, builder.Bounds);
        Assert.Equal(0, builder.LineCount);
        Assert.False(builder.IsTruncated);

        builder.FontStore = null;
        builder.Build("Hello");
        Assert.Equal(0, builder.Glyphs.Length);
        Assert.Equal(Vector2.Zero, builder.Bounds);
        Assert.Equal(0, builder.LineCount);
        Assert.False(builder.IsTruncated);
    }

    [Fact]
    public void SingleLineComputesBaselineAlignedGlyphRectsAndBounds()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 20f),
        };

        builder.Build("A B");

        Assert.Equal(1, builder.LineCount);
        Assert.False(builder.IsTruncated);
        Assert.Equal(2, builder.Glyphs.Length);

        var glyphA = builder.Glyphs[0];
        var glyphB = builder.Glyphs[1];

        // Ascender = 0.8 * 20 = 16; A offset = (0.05, -0.7) * 20 = (1, -14) => top = 2; size = (0.5, 0.7) * 20 = (10, 14).
        Assert.Equal(new RectangleF(1f, 2f, 10f, 14f), glyphA.DrawRectangle);
        Assert.Equal(0, glyphA.SourceCharIndex);
        Assert.Equal(0, glyphA.LineIndex);
        Assert.Equal(GlyphAtlasKind.Msdf, glyphA.AtlasKind);
        Assert.Same(store.Atlas.Texture, glyphA.Texture);

        // A advance = 0.6 * 20 = 12; space advance = 0.3 * 20 = 6 => B originX = 18; B offset.X = 0.05 * 20 = 1 => X = 19.
        Assert.Equal(new RectangleF(19f, 2f, 10f, 14f), glyphB.DrawRectangle);
        Assert.Equal(2, glyphB.SourceCharIndex);
        Assert.Equal(0, glyphB.LineIndex);

        // Total width = 12 + 6 + 12 = 30; full line height = 1.2 * 20 = 24.
        Assert.Equal(new Vector2(30f, 24f), builder.Bounds);
    }

    [Fact]
    public void PairwiseKerningAdjustsHorizontalPlacementAndDisabledForFixedWidth()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 20f),
        };

        // Synthetic store defines kerning('A', 'V') = -0.1 em (-2 px at size 20).
        builder.Build("AV");
        var kernedV = builder.Glyphs[1].DrawRectangle.X;
        var kernedWidth = builder.Bounds.X;

        // Without kerning: A advance = 12, V offset.X = 1 => 13; with -2 kerning => 11.
        Assert.Equal(11f, kernedV, precision: 3);
        Assert.Equal(22f, kernedWidth, precision: 3);

        // FixedWidth uses '0' advance (0.5 * 20 = 10 px per cell) and disables kerning.
        builder.Font = new FontUsage("Test", 20f, fixedWidth: true);
        builder.Build("AV");
        Assert.Equal(20f, builder.Bounds.X, precision: 3);
        Assert.Equal(2, builder.Glyphs.Length);
    }

    [Fact]
    public void CharacterAndLineSpacingExpandGlyphPositionsAndBounds()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            AllowMultiline = true,
            Spacing = new Vector2(2f, 5f),
        };

        builder.Build("AA\nA");

        Assert.Equal(2, builder.LineCount);
        Assert.Equal(3, builder.Glyphs.Length);

        // Line 0: A (advance 6) + spacing 2 + A (advance 6) = 14.
        Assert.Equal(14f, builder.Bounds.X, precision: 3);

        // Line height = 12, line step = 12 + 5 = 17 => total height = 12 + 17 = 29.
        Assert.Equal(29f, builder.Bounds.Y, precision: 3);
        Assert.Equal(builder.Glyphs[0].DrawRectangle.Y + 17f, builder.Glyphs[2].DrawRectangle.Y, precision: 3);
    }

    [Fact]
    public void UseFullGlyphHeightFalseTightensVerticalBoundsToInk()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 20f),
            UseFullGlyphHeight = true,
        };

        builder.Build("A");
        var fullHeight = builder.Bounds.Y;
        var fullTop = builder.Glyphs[0].DrawRectangle.Y;

        builder.UseFullGlyphHeight = false;
        builder.Build("A");

        Assert.Equal(24f, fullHeight, precision: 3);
        Assert.Equal(2f, fullTop, precision: 3);
        Assert.Equal(14f, builder.Bounds.Y, precision: 3);
        Assert.Equal(0f, builder.Glyphs[0].DrawRectangle.Y, precision: 3);
    }

    [Fact]
    public void ExplicitNewlinesSplitLinesWhenAllowMultilineTrueAndAreIgnoredWhenFalse()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            AllowMultiline = true,
        };

        builder.Build("A\nB\r\nC\n");
        Assert.Equal(4, builder.LineCount);
        Assert.Equal(3, builder.Glyphs.Length);
        Assert.Equal(0, builder.Glyphs[0].LineIndex);
        Assert.Equal(1, builder.Glyphs[1].LineIndex);
        Assert.Equal(2, builder.Glyphs[2].LineIndex);
        Assert.Equal(48f, builder.Bounds.Y, precision: 3);

        builder.AllowMultiline = false;
        builder.Build("A\nB\r\nC");
        Assert.Equal(1, builder.LineCount);
        Assert.Equal(3, builder.Glyphs.Length);
        Assert.Equal(0, builder.Glyphs[0].LineIndex);
        Assert.Equal(0, builder.Glyphs[1].LineIndex);
        Assert.Equal(0, builder.Glyphs[2].LineIndex);
        Assert.Equal(12f, builder.Bounds.Y, precision: 3);
    }

    [Fact]
    public void MaxWidthWordWrappingMovesWholeWordsAndTrimsTrailingWhitespace()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            AllowMultiline = true,
            // Each letter advance = 6, space = 3. "AA BB" = 12 + 3 + 12 = 27. MaxWidth = 20 wraps "BB" onto line 1.
            MaxWidth = 20f,
        };

        builder.Build("AA BB CC");

        Assert.Equal(3, builder.LineCount);
        Assert.Equal(6, builder.Glyphs.Length);
        Assert.Equal(0, builder.Glyphs[0].LineIndex);
        Assert.Equal(0, builder.Glyphs[1].LineIndex);
        Assert.Equal(1, builder.Glyphs[2].LineIndex);
        Assert.Equal(1, builder.Glyphs[3].LineIndex);
        Assert.Equal(2, builder.Glyphs[4].LineIndex);
        Assert.Equal(2, builder.Glyphs[5].LineIndex);

        // Trailing space trimmed so max line width is exactly 12 ("AA" / "BB" / "CC").
        Assert.Equal(12f, builder.Bounds.X, precision: 3);
        Assert.Equal(builder.Glyphs[0].DrawRectangle.X, builder.Glyphs[2].DrawRectangle.X, precision: 3);
    }

    [Fact]
    public void MaxWidthLongTokenFallsBackToCharacterBreaking()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            AllowMultiline = true,
            // Each letter advance = 6 => max 2 letters (12 px) per line.
            MaxWidth = 13f,
        };

        builder.Build("AAAAA");

        Assert.Equal(3, builder.LineCount);
        Assert.Equal(5, builder.Glyphs.Length);
        Assert.Equal(0, builder.Glyphs[0].LineIndex);
        Assert.Equal(0, builder.Glyphs[1].LineIndex);
        Assert.Equal(1, builder.Glyphs[2].LineIndex);
        Assert.Equal(1, builder.Glyphs[3].LineIndex);
        Assert.Equal(2, builder.Glyphs[4].LineIndex);
        Assert.True(builder.Bounds.X <= 13f);
    }

    [Fact]
    public void HorizontalAlignmentShiftsShorterLinesLeftCentreAndRight()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            AllowMultiline = true,
            Alignment = TextAlignment.Left,
        };

        // Line 0 ("AAAA"): width = 24. Line 1 ("A"): width = 6. Difference = 18.
        builder.Build("AAAA\nA");
        var leftLine1X = builder.Glyphs[4].DrawRectangle.X;

        builder.Alignment = TextAlignment.Centre;
        builder.Build("AAAA\nA");
        var centreLine1X = builder.Glyphs[4].DrawRectangle.X;

        builder.Alignment = TextAlignment.Right;
        builder.Build("AAAA\nA");
        var rightLine1X = builder.Glyphs[4].DrawRectangle.X;

        Assert.Equal(leftLine1X + 9f, centreLine1X, precision: 3);
        Assert.Equal(leftLine1X + 18f, rightLine1X, precision: 3);
    }

    [Fact]
    public void SingleLineTruncationAppendsDefaultAndCustomEllipsisWithinMaxWidth()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
            Truncate = true,
            // Each letter = 6, ellipsis '…' = 8.
            MaxWidth = 24f,
        };

        // Fits exactly ("AAAA" = 24 <= 24) => not truncated.
        builder.Build("AAAA");
        Assert.False(builder.IsTruncated);
        Assert.Equal(4, builder.Glyphs.Length);

        // Overflows ("AAAAA" = 30 > 24) => keeps "AA" (12) + "…" (8) = 20 <= 24.
        builder.Build("AAAAA");
        Assert.True(builder.IsTruncated);
        Assert.True(builder.Bounds.X <= 24f);
        Assert.Equal(3, builder.Glyphs.Length);
        Assert.Equal(store.Atlas.EllipsisTextureCoords, builder.Glyphs[2].TextureCoords);

        // Custom ellipsis "..." (3 * 3 = 9 px) => keeps "AA" (12) + "..." (9) = 21 <= 24.
        builder.EllipsisString = "...";
        builder.Build("AAAAA");
        Assert.True(builder.IsTruncated);
        Assert.True(builder.Bounds.X <= 24f);
        Assert.Equal(5, builder.Glyphs.Length);

        // Tiny MaxWidth = 0f => truncated with zero glyphs.
        builder.MaxWidth = 0f;
        builder.Build("AAAAA");
        Assert.True(builder.IsTruncated);
        Assert.Equal(0, builder.Glyphs.Length);
        Assert.Equal(0f, builder.Bounds.X);
    }

    [Fact]
    public void SurrogatePairRunesProduceSingleGlyphWithUtf16SourceCharIndex()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
        };

        const string text = "A\U0001F600B";
        builder.Build(text);

        Assert.Equal(3, builder.Glyphs.Length);
        Assert.Equal(0, builder.Glyphs[0].SourceCharIndex);
        Assert.Equal(1, builder.Glyphs[1].SourceCharIndex);
        Assert.Equal(3, builder.Glyphs[2].SourceCharIndex);
    }

    [Fact]
    public void SteadyStateBuildAllocatesZeroBytes()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 16f),
            AllowMultiline = true,
            MaxWidth = 80f,
            Alignment = TextAlignment.Centre,
        };

        const string sample_multiline = "AA BB CC AAAAA BB CC";
        const string sample_truncated = "AAAAAAAAAAAA";

        // Warm up internal buffers for both multi-line and single-line truncation paths.
        builder.Build(sample_multiline);
        builder.AllowMultiline = false;
        builder.Truncate = true;
        builder.Build(sample_truncated);

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 64; i++)
        {
            builder.AllowMultiline = true;
            builder.Truncate = false;
            builder.Build(sample_multiline);

            builder.AllowMultiline = false;
            builder.Truncate = true;
            builder.Build(sample_truncated);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void InvalidConfigurationThrowsArgumentOutOfRangeException()
    {
        var builder = new TextBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.MaxWidth = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.MaxWidth = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Alignment = (TextAlignment)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Spacing = new Vector2(float.NaN, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Spacing = new Vector2(0f, float.PositiveInfinity));
    }

    [Fact]
    public void CaretMeasurementAndHitTestingHandleKerningSpacingSurrogatesAndEmptyText()
    {
        var store = createSyntheticStore();
        var builder = new TextBuilder(store)
        {
            Font = new FontUsage("Test", 10f),
        };

        // Empty text still resolves LineHeight (1.2 * 10 = 12) and returns 0 caret bounds.
        builder.Build(ReadOnlySpan<char>.Empty);
        Assert.Equal(12f, builder.LineHeight);
        Assert.Equal(0f, builder.GetCaretX(0));
        Assert.Equal(0f, builder.GetCaretX(5));
        Assert.Equal(0, builder.GetCharIndexAtX(-10f));
        Assert.Equal(0, builder.GetCharIndexAtX(10f));

        // "AV 😀": 'A'=6, 'V' with kerning(-0.1*10=-1) => origin 5, advance 6 => end 11;
        // ' ' advance 3 => end 14; '😀' (2 UTF-16 chars at index 3..5) advance 10 => end 24.
        const string sample = "AV \U0001F600";
        builder.Build(sample);

        Assert.Equal(0f, builder.GetCaretX(0));
        Assert.Equal(6f, builder.GetCaretX(1));
        Assert.Equal(11f, builder.GetCaretX(2));
        Assert.Equal(14f, builder.GetCaretX(3));
        // Index 4 is inside the surrogate pair [3..5]: must snap safely to the Rune start (14).
        Assert.Equal(14f, builder.GetCaretX(4));
        Assert.Equal(24f, builder.GetCaretX(5));

        // Hit-testing snaps to nearest Rune boundary and never returns mid-surrogate index 4.
        Assert.Equal(0, builder.GetCharIndexAtX(-5f));
        Assert.Equal(0, builder.GetCharIndexAtX(2f));
        Assert.Equal(1, builder.GetCharIndexAtX(4.5f));
        Assert.Equal(2, builder.GetCharIndexAtX(10f));
        Assert.Equal(3, builder.GetCharIndexAtX(13f));
        Assert.Equal(3, builder.GetCharIndexAtX(16f)); // < midpoint (14 + 24)/2 = 19
        Assert.Equal(5, builder.GetCharIndexAtX(20f)); // >= midpoint 19
        Assert.Equal(5, builder.GetCharIndexAtX(100f));

        // Extra spacing between characters places caret at end of rune before gap.
        builder.Spacing = new Vector2(4f, 0f);
        builder.Build("AB");
        Assert.Equal(0f, builder.GetCaretX(0));
        Assert.Equal(6f, builder.GetCaretX(1));
        Assert.Equal(16f, builder.GetCaretX(2));
        Assert.Equal(1, builder.GetCharIndexAtX(7.5f));
        Assert.Equal(1, builder.GetCharIndexAtX(8.5f));
        Assert.Equal(2, builder.GetCharIndexAtX(15f));
    }

    private static SyntheticFontStore createSyntheticStore()
    {
        var texture = new SyntheticTexture(256, 256);
        var atlas = new SyntheticFontAtlas(texture);
        return new SyntheticFontStore(atlas);
    }

    private sealed class SyntheticTexture : ITexture
    {
        public SyntheticTexture(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public int Width { get; }

        public int Height { get; }

        public void SetData(ReadOnlySpan<byte> rgbaPixels)
        {
        }

        public void SetData(RectangleI destination, ReadOnlySpan<byte> rgbaPixels)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class SyntheticFontAtlas : IFontAtlas
    {
        private readonly Dictionary<int, GlyphMetrics> glyphs = [];
        private readonly MsdfRenderParameters msdfParameters = new(4f, 256, 256);

        public SyntheticFontAtlas(ITexture texture)
        {
            Texture = texture;
            Metrics = new FontMetrics(ascender: 0.8f, descender: -0.2f, lineHeight: 1.2f);
            EllipsisTextureCoords = new RectangleF(0.75f, 0f, 0.25f, 0.25f);

            // Whitespace (no visual bounds).
            glyphs[' '] = new GlyphMetrics(RectangleF.EMPTY, Vector2.Zero, Vector2.Zero, xAdvance: 0.3f);

            // Letters A, B, C, V: uniform 0.6 em advance, 0.5x0.7 em quad at bearing (0.05, -0.7).
            var letterUv = new RectangleF(0f, 0f, 0.25f, 0.25f);
            var letterMetrics = new GlyphMetrics(letterUv, new Vector2(0.05f, -0.7f), new Vector2(0.5f, 0.7f), xAdvance: 0.6f);
            glyphs['A'] = letterMetrics;
            glyphs['B'] = letterMetrics;
            glyphs['C'] = letterMetrics;
            glyphs['V'] = letterMetrics;

            // Digit '0' for FixedWidth cell sizing (0.5 em).
            glyphs['0'] = new GlyphMetrics(letterUv, new Vector2(0.05f, -0.7f), new Vector2(0.4f, 0.7f), xAdvance: 0.5f);

            // Period '.' for custom ellipsis "...".
            glyphs['.'] = new GlyphMetrics(new RectangleF(0.5f, 0f, 0.1f, 0.1f), new Vector2(0.05f, -0.15f), new Vector2(0.15f, 0.15f), xAdvance: 0.3f);

            // Unicode ellipsis '…' (U+2026).
            glyphs['…'] = new GlyphMetrics(EllipsisTextureCoords, new Vector2(0.05f, -0.15f), new Vector2(0.7f, 0.15f), xAdvance: 0.8f);

            // Non-BMP emoji U+1F600.
            glyphs[0x1F600] = new GlyphMetrics(new RectangleF(0.25f, 0.25f, 0.25f, 0.25f), new Vector2(0f, -0.8f), new Vector2(1.0f, 0.9f), xAdvance: 1.0f);
        }

        public ITexture Texture { get; }

        public RectangleF EllipsisTextureCoords { get; }

        public GlyphAtlasKind Kind => GlyphAtlasKind.Msdf;

        public FontMetrics Metrics { get; }

        public bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph)
        {
            if (glyphs.TryGetValue(codepoint.Value, out var metrics))
            {
                glyph = new ResolvedGlyph(
                    metrics,
                    metrics.HasVisualBounds ? Texture : null,
                    GlyphAtlasKind.Msdf,
                    metrics.HasVisualBounds ? msdfParameters : default);
                return true;
            }

            glyph = default;
            return false;
        }

        public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
        {
            glyph = new ResolvedGlyph(glyphs['A'], Texture, GlyphAtlasKind.Msdf, msdfParameters);
            return true;
        }

        public float GetKerning(Rune left, Rune right)
            => left.Value == 'A' && right.Value == 'V' ? -0.1f : 0f;

        public void Dispose() => Texture.Dispose();
    }

    private sealed class SyntheticFontStore : IFontStore
    {
        public SyntheticFontStore(SyntheticFontAtlas atlas)
        {
            Atlas = atlas;
        }

        public SyntheticFontAtlas Atlas { get; }

        public IFontAtlas? GetAtlas(FontUsage font) => Atlas;

        public bool TryGetGlyph(FontUsage font, Rune codepoint, out ResolvedGlyph glyph)
            => Atlas.TryGetGlyph(codepoint, font.Size, out glyph) || Atlas.TryGetFallbackGlyph(font.Size, out glyph);

        public float GetKerning(FontUsage font, Rune left, Rune right)
            => Atlas.GetKerning(left, right);
    }
}
