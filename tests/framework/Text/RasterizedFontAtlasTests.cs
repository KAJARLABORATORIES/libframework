using System.Numerics;
using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.Text.Rasterization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Text;

public sealed class RasterizedFontAtlasTests
{
    private const string fixture_prefix = "kajarlabs.Framework.Tests.Text.Fixtures";
    private const float metric_tolerance = 1e-4f;

    [Fact]
    public void LoadsCompactTtfFixtureWithAccurateMetricsGlyphsKerningAndSupplementaryRune()
    {
        var renderer = new RecordingRenderer();
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);

        // Probing without .ttf suffix must resolve compact-test.ttf automatically.
        using var atlas = RasterizedFontAtlas.TryLoad(renderer, resources, "compact-test", pageWidth: 128, pageHeight: 128);

        Assert.NotNull(atlas);
        Assert.Equal(GlyphAtlasKind.Rasterized, atlas.Kind);
        Assert.Equal(128, atlas.PageWidth);
        Assert.Equal(128, atlas.PageHeight);
        Assert.Equal(0, atlas.PageCount); // Lazy GPU page allocation until first visual glyph is rasterized.

        // Vertical metrics from compact-test.ttf: unitsPerEm=1000, ascent=800, descent=-200, lineGap=200.
        Assert.Equal(0.8f, atlas.Metrics.Ascender, metric_tolerance);
        Assert.Equal(-0.2f, atlas.Metrics.Descender, metric_tolerance);
        Assert.Equal(1.2f, atlas.Metrics.LineHeight, metric_tolerance);

        // 'A': box [25, 0]..[625, 720], advance=650 -> at 50px: offset ~(0.025, -0.72), size ~(0.6, 0.72), advance=0.65
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 50f, out var glyphA));
        Assert.Equal(GlyphAtlasKind.Rasterized, glyphA.Kind);
        Assert.Equal(default, glyphA.MsdfParameters);
        Assert.NotNull(glyphA.Texture);
        Assert.Same(atlas.GetPage(0), glyphA.Texture);
        Assert.True(glyphA.Metrics.HasVisualBounds);
        Assert.Equal(0.65f, glyphA.Metrics.XAdvance, metric_tolerance);
        Assert.InRange(glyphA.Metrics.Offset.X, 0f, 0.05f);
        Assert.InRange(glyphA.Metrics.Offset.Y, -0.76f, -0.68f);
        Assert.InRange(glyphA.Metrics.Size.X, 0.56f, 0.64f);
        Assert.InRange(glyphA.Metrics.Size.Y, 0.68f, 0.76f);
        Assert.Equal(0, glyphA.Metrics.PageIndex);
        Assert.Equal(1, atlas.PageCount);

        // Verify uploaded pixels for 'A' contain non-zero white coverage inside Bounds and 1px transparent gutter around it.
        var page = renderer.CreatedTextures[0];
        var boundsA = new RectangleI(
            (int)MathF.Round(glyphA.Metrics.TextureCoords.X * 128f),
            (int)MathF.Round(glyphA.Metrics.TextureCoords.Y * 128f),
            (int)MathF.Round(glyphA.Metrics.TextureCoords.Width * 128f),
            (int)MathF.Round(glyphA.Metrics.TextureCoords.Height * 128f));

        var nonZeroAlphaCount = 0;

        for (var y = boundsA.Top; y < boundsA.Bottom; y++)
        {
            for (var x = boundsA.Left; x < boundsA.Right; x++)
            {
                var (r, g, b, a) = page.GetPixel(x, y);
                Assert.Equal((byte)255, r);
                Assert.Equal((byte)255, g);
                Assert.Equal((byte)255, b);

                if (a > 0)
                    nonZeroAlphaCount++;
            }
        }

        Assert.True(nonZeroAlphaCount > 0);
        Assert.Equal((0, 0, 0, 0), page.GetPixel(boundsA.Left - 1, boundsA.Top));
        Assert.Equal((0, 0, 0, 0), page.GetPixel(boundsA.Right, boundsA.Top));
        Assert.Equal((0, 0, 0, 0), page.GetPixel(boundsA.Left, boundsA.Top - 1));
        Assert.Equal((0, 0, 0, 0), page.GetPixel(boundsA.Left, boundsA.Bottom));

        // 'g': descender extends below baseline (yMin=-200, yMax=500 -> offsetY ~ -0.5, sizeY ~ 0.7, bottom > 0).
        Assert.True(atlas.TryGetGlyph(new Rune('g'), 50f, out var glyphG));
        Assert.Equal(0.56f, glyphG.Metrics.XAdvance, metric_tolerance);
        Assert.InRange(glyphG.Metrics.Offset.Y, -0.54f, -0.46f);
        Assert.InRange(glyphG.Metrics.Offset.Y + glyphG.Metrics.Size.Y, 0.16f, 0.24f);

        // Whitespace (' '): no texture or visual bounds, preserves horizontal advance (0.25 em).
        Assert.True(atlas.TryGetGlyph(new Rune(' '), 50f, out var glyphSpace));
        Assert.Null(glyphSpace.Texture);
        Assert.False(glyphSpace.Metrics.HasVisualBounds);
        Assert.Equal(RectangleF.EMPTY, glyphSpace.Metrics.TextureCoords);
        Assert.Equal(Vector2.Zero, glyphSpace.Metrics.Offset);
        Assert.Equal(Vector2.Zero, glyphSpace.Metrics.Size);
        Assert.Equal(0.25f, glyphSpace.Metrics.XAdvance, metric_tolerance);

        // Non-BMP supplementary Rune (U+1F600 via cmap Format 12).
        Assert.True(atlas.TryGetGlyph(new Rune(0x1F600), 40f, out var glyphEmoji));
        Assert.NotNull(glyphEmoji.Texture);
        Assert.Equal(1.0f, glyphEmoji.Metrics.XAdvance, metric_tolerance);

        // .notdef fallback glyph.
        Assert.True(atlas.TryGetFallbackGlyph(32f, out var fallback));
        Assert.NotNull(fallback.Texture);
        Assert.True(fallback.Metrics.HasVisualBounds);
        Assert.Equal(0.6f, fallback.Metrics.XAdvance, metric_tolerance);

        // Missing glyph returns false and leaves out parameter default.
        Assert.False(atlas.TryGetGlyph(new Rune('Z'), 32f, out var missing));
        Assert.Equal(default, missing);

        // Em-normalized pairwise kerning ('A','V') = -60/1000 = -0.06, ('V','A') = -50/1000 = -0.05.
        Assert.Equal(-0.06f, atlas.GetKerning(new Rune('A'), new Rune('V')), metric_tolerance);
        Assert.Equal(-0.05f, atlas.GetKerning(new Rune('V'), new Rune('A')), metric_tolerance);
        Assert.Equal(0f, atlas.GetKerning(new Rune('A'), new Rune('g')), metric_tolerance);
        Assert.Equal(0f, atlas.GetKerning(new Rune('Z'), new Rune('A')), metric_tolerance);
    }

    [Fact]
    public async Task LoadsAsyncWithExtensionProbingAndSupportsCancellation()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);

        using var atlas = await RasterizedFontAtlas.TryLoadAsync(
            renderer,
            resources,
            "compact-test.ttf",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(atlas);
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 24f, out var glyphA));
        Assert.NotNull(glyphA.Texture);

        Assert.Null(RasterizedFontAtlas.TryLoad(renderer, resources, "does-not-exist"));
        Assert.Null(RasterizedFontAtlas.TryLoad(renderer, resources, "   "));
        Assert.Null(await RasterizedFontAtlas.TryLoadAsync(
            renderer,
            resources,
            "does-not-exist",
            cancellationToken: TestContext.Current.CancellationToken));

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RasterizedFontAtlas.TryLoadAsync(renderer, resources, "compact-test", cancellationToken: cts.Token));
    }

    [Fact]
    public void QuantizesSizesCachesEntriesAndGrowsAcrossMultipleAtlasPages()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);

        // Small 32x32 pages force multi-page growth when rasterizing multiple glyphs and sizes.
        using var atlas = RasterizedFontAtlas.TryLoad(renderer, resources, "compact-test", pageWidth: 32, pageHeight: 32, padding: 1);
        Assert.NotNull(atlas);

        // 19.6f and 20.4f both quantize to 20px and must return the exact same cached glyph entry.
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 19.6f, out var glyphA1));
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 20.4f, out var glyphA2));
        Assert.Equal(glyphA1, glyphA2);
        Assert.Equal(1, atlas.CachedGlyphCount);

        // Rasterize several distinct glyphs/sizes to overflow page 0 into additional pages.
        Rune[] runes = [new('A'), new('V'), new('g'), new('!'), new(0x1F600)];
        float[] sizes = [16f, 20f, 24f];

        foreach (var size in sizes)
        {
            foreach (var rune in runes)
            {
                Assert.True(atlas.TryGetGlyph(rune, size, out var resolved));
                Assert.NotNull(resolved.Texture);
                Assert.Same(atlas.GetPage(resolved.Metrics.PageIndex), resolved.Texture);
            }
        }

        Assert.True(atlas.PageCount > 1);
        Assert.Equal(runes.Length * sizes.Length, atlas.CachedGlyphCount);
    }

    [Fact]
    public void CachedLookupFallbackAndKerningAllocateZeroBytesInSteadyState()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);
        using var atlas = RasterizedFontAtlas.TryLoad(renderer, resources, "compact-test")!;

        var runeA = new Rune('A');
        var runeV = new Rune('V');
        var runeMissing = new Rune('Z');

        // Warm up caches and JIT.
        for (var i = 0; i < 8; i++)
        {
            _ = atlas.TryGetGlyph(runeA, 24f, out _);
            _ = atlas.TryGetGlyph(runeMissing, 24f, out _);
            _ = atlas.TryGetFallbackGlyph(24f, out _);
            _ = atlas.GetKerning(runeA, runeV);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        var totalKerning = 0f;

        for (var i = 0; i < 1000; i++)
        {
            Assert.True(atlas.TryGetGlyph(runeA, 24f, out _));
            Assert.False(atlas.TryGetGlyph(runeMissing, 24f, out _));
            Assert.True(atlas.TryGetFallbackGlyph(24f, out _));
            totalKerning += atlas.GetKerning(runeA, runeV);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(totalKerning < 0f);
    }

    [Fact]
    public void ReturnsFalseAndLogsWarningWhenGlyphExceedsAtlasPageBounds()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);
        using var loggerProvider = new CapturingLoggerProvider();
        var logger = loggerProvider.CreateLogger("RasterizedFontTest");

        using var atlas = RasterizedFontAtlas.TryLoad(
            renderer,
            resources,
            "compact-test",
            pageWidth: 16,
            pageHeight: 16,
            padding: 1,
            logger: logger);
        Assert.NotNull(atlas);

        // At 64px, 'A' is ~39x47px > 14x14 max region -> returns false cleanly without allocating pages.
        Assert.False(atlas.TryGetGlyph(new Rune('A'), 64f, out var oversized));
        Assert.Equal(default, oversized);
        Assert.Equal(0, atlas.PageCount);
        Assert.Contains(loggerProvider.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public void RejectsMalformedFontDataCleanlyWithoutLeakingGpuTextures()
    {
        var fakeWindow = new nint(0x4400);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var loggerProvider = new CapturingLoggerProvider();
        var logger = loggerProvider.CreateLogger("RasterizedFontTest");

        using var embedded = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);
        var validTtf = embedded.GetBytes("compact-test.ttf")!;

        Assert.Null(RasterizedFontAtlas.TryLoad(gpuRenderer, ReadOnlySpan<byte>.Empty, logger: logger));
        Assert.Null(RasterizedFontAtlas.TryLoad(gpuRenderer, [0x00, 0x01, 0x02, 0x03], logger: logger));
        Assert.Null(RasterizedFontAtlas.TryLoad(gpuRenderer, validTtf.AsSpan(0, 32), logger: logger));

        // Corrupt unitsPerEm to 0 in a copy of the valid font header.
        var zeroEmTtf = (byte[])validTtf.Clone();
        var headOffset = findTableOffset(zeroEmTtf, "head");
        zeroEmTtf[headOffset + 18] = 0;
        zeroEmTtf[headOffset + 19] = 0;
        Assert.Null(RasterizedFontAtlas.TryLoad(gpuRenderer, zeroEmTtf, logger: logger));

        Assert.Equal(1, gpuRenderer.TextureManager!.LiveTextureCount); // Only WhitePixel.
        Assert.Equal(4, loggerProvider.Entries.Count(e => e.Level == LogLevel.Error));
    }

    [Fact]
    public void DisposesAllOwnedGpuPagesDeterministicallyAndRejectsPostDisposeAccess()
    {
        var fakeWindow = new nint(0x4500);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);
        var atlas = RasterizedFontAtlas.TryLoad(gpuRenderer, resources, "compact-test", pageWidth: 32, pageHeight: 32, padding: 1);

        Assert.NotNull(atlas);
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 24f, out var glyphA));
        Assert.True(atlas.TryGetGlyph(new Rune('V'), 24f, out _));
        Assert.True(atlas.TryGetGlyph(new Rune('g'), 24f, out _));
        Assert.True(atlas.TryGetGlyph(new Rune(0x1F600), 24f, out _));
        Assert.True(atlas.PageCount >= 2);

        var expectedPages = atlas.PageCount;
        Assert.Equal(1 + expectedPages, gpuRenderer.TextureManager!.LiveTextureCount);

        // Verify valid quad submission with resolved rasterized glyph.
        gpuRenderer.BeginFrame();
        gpuRenderer.DrawQuad(
            glyphA.Texture!,
            new RectangleF(10f, 10f, 24f, 24f),
            glyphA.Metrics.TextureCoords,
            Color4.WHITE);
        gpuRenderer.EndFrame();
        Assert.Equal(1, gpuRenderer.LastFrameQuadCount);

        // Reject invalid fontSize values before disposal.
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryGetGlyph(new Rune('A'), 0f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryGetGlyph(new Rune('A'), float.NaN, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryGetFallbackGlyph(-8f, out _));

        // First Dispose releases all owned GPU pages; second Dispose is an idempotent no-op.
        atlas.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);
        atlas.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        // Two frames flush deferred disposals through fence tracking.
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        Assert.Equal(expectedPages, backend.ReleasedTextureCount);

        Assert.Throws<ObjectDisposedException>(() => atlas.GetPage(0));
        Assert.Throws<ObjectDisposedException>(() => atlas.TryGetGlyph(new Rune('A'), 16f, out _));
        Assert.Throws<ObjectDisposedException>(() => atlas.TryGetFallbackGlyph(16f, out _));
        Assert.Throws<ObjectDisposedException>(() => atlas.GetKerning(new Rune('A'), new Rune('V')));
    }

    [Fact]
    public async Task HandlesConcurrentGlyphRequestsThreadSafely()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(RasterizedFontAtlasTests).Assembly, fixture_prefix);
        using var atlas = RasterizedFontAtlas.TryLoad(renderer, resources, "compact-test", pageWidth: 64, pageHeight: 64, padding: 1)!;

        Rune[] runes = [new('A'), new('V'), new('g'), new('!'), new(' '), new(0x1F600)];
        float[] sizes = [16f, 24f, 32f];

        var tasks = new Task[8];

        for (var t = 0; t < tasks.Length; t++)
        {
            tasks[t] = Task.Run(() =>
            {
                for (var iter = 0; iter < 50; iter++)
                {
                    foreach (var size in sizes)
                    {
                        foreach (var rune in runes)
                        {
                            Assert.True(atlas.TryGetGlyph(rune, size, out var glyph));

                            if (rune.Value == ' ')
                                Assert.Null(glyph.Texture);
                            else
                                Assert.NotNull(glyph.Texture);
                        }

                        Assert.True(atlas.TryGetFallbackGlyph(size, out var fb));
                        Assert.NotNull(fb.Texture);
                        _ = atlas.GetKerning(new Rune('A'), new Rune('V'));
                    }
                }
            }, TestContext.Current.CancellationToken);
        }

        await Task.WhenAll(tasks);
        Assert.Equal(runes.Length * sizes.Length, atlas.CachedGlyphCount);
    }

    [Fact]
    public void HandlesNoFallbackAndRasterizerExceptionsGracefully()
    {
        using var renderer = new NullRenderer(640, 480);
        using var loggerProvider = new CapturingLoggerProvider();
        var logger = loggerProvider.CreateLogger("StubRasterizerTest");

        var stub = new FaultingFontRasterizer();
        var textureAtlas = new TextureAtlas(renderer, pageWidth: 32, pageHeight: 32, padding: 1);
        using var fontAtlas = new RasterizedFontAtlas(stub, textureAtlas, logger);

        // No fallback glyph defined.
        Assert.False(fontAtlas.TryGetFallbackGlyph(16f, out var fb));
        Assert.Equal(default, fb);

        // MeasureGlyph throws -> logged as Warning, returns false, no pages allocated.
        stub.ThrowOnMeasure = true;
        Assert.False(fontAtlas.TryGetGlyph(new Rune('A'), 16f, out _));
        Assert.Equal(0, fontAtlas.PageCount);

        // TryRasterizeGlyph throws -> logged as Warning, returns false, pooled buffer returned cleanly.
        stub.ThrowOnMeasure = false;
        stub.ThrowOnRasterize = true;
        Assert.False(fontAtlas.TryGetGlyph(new Rune('A'), 16f, out _));
        Assert.Equal(0, fontAtlas.PageCount);
        Assert.Equal(2, loggerProvider.Entries.Count(e => e.Level == LogLevel.Warning));

        fontAtlas.Dispose();
        Assert.True(stub.IsDisposed);
    }

    private sealed class FaultingFontRasterizer : IFontRasterizer
    {
        public bool ThrowOnMeasure { get; set; }

        public bool ThrowOnRasterize { get; set; }

        public bool IsDisposed { get; private set; }

        public FontMetrics Metrics => new(0.8f, -0.2f, 1.2f);

        public bool HasFallbackGlyph => false;

        public int FallbackGlyphIndex => 0;

        public bool TryFindGlyphIndex(Rune codepoint, out int glyphIndex)
        {
            glyphIndex = codepoint.Value == 'A' ? 1 : 0;
            return glyphIndex > 0;
        }

        public RasterizedGlyphData MeasureGlyph(int glyphIndex, int pixelSize)
        {
            if (ThrowOnMeasure)
                throw new InvalidDataException("Simulated measure failure.");

            return new RasterizedGlyphData(glyphIndex, 4, 4, 0, -4, 0.5f);
        }

        public bool TryRasterizeGlyph(int glyphIndex, int pixelSize, byte[] destination, int stride)
        {
            if (ThrowOnRasterize)
                throw new InvalidDataException("Simulated rasterize failure.");

            return false;
        }

        public float GetKerning(Rune left, Rune right) => 0f;

        public void Dispose() => IsDisposed = true;
    }

    private static int findTableOffset(byte[] fontBytes, string tag)
    {
        var numTables = (fontBytes[4] << 8) | fontBytes[5];

        for (var i = 0; i < numTables; i++)
        {
            var entry = 12 + (i * 16);

            if (fontBytes[entry] == tag[0]
                && fontBytes[entry + 1] == tag[1]
                && fontBytes[entry + 2] == tag[2]
                && fontBytes[entry + 3] == tag[3])
            {
                return (fontBytes[entry + 8] << 24)
                    | (fontBytes[entry + 9] << 16)
                    | (fontBytes[entry + 10] << 8)
                    | fontBytes[entry + 11];
            }
        }

        throw new InvalidOperationException($"Table '{tag}' not found in test fixture.");
    }

    private sealed class TrackingGpuBackend : StubGpuBackend
    {
        public int ReleasedTextureCount { get; private set; }

        public override void ReleaseTexture(nint device, nint texture) => ReleasedTextureCount++;
    }

    private sealed class RecordingRenderer : IRenderer
    {
        public List<RecordingTexture> CreatedTextures { get; } = [];

        public Viewport Viewport => new(new RectangleI(0, 0, 100, 100));

        public ITexture WhitePixel => throw new NotSupportedException();

        public int LastFrameDrawCallCount => 0;

        public int LastFrameQuadCount => 0;

        public ITexture CreateTexture(int width, int height)
        {
            var texture = new RecordingTexture(width, height);
            CreatedTextures.Add(texture);
            return texture;
        }

        public void Clear(Color4 color)
        {
        }

        public void SetBlending(BlendingParameters blending)
        {
        }

        public void SetSampler(TextureSamplerParameters sampler)
        {
        }

        public void SetScissor(RectangleI? scissor)
        {
        }

        public void PushMasking(in MaskingParameters masking)
        {
        }

        public void PopMasking()
        {
        }

        public void SetProjection(Matrix4x4? projection)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, Color4 color)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color)
        {
        }

        public void DrawQuad(ITexture texture, Quad destination, Color4 color)
        {
        }

        public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color)
        {
        }

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color)
        {
        }

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color)
        {
        }

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
        {
        }

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
        {
        }

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
        {
        }

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
        {
        }

        public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawEdgeEffect(
            RectangleF destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
        {
        }

        public void DrawEdgeEffect(
            Quad destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
        {
        }
    }

    private sealed class RecordingTexture : ITexture
    {
        private readonly byte[] pixels;

        public RecordingTexture(int width, int height)
        {
            Width = width;
            Height = height;
            pixels = new byte[width * height * 4];
            Array.Fill(pixels, (byte)0xCC);
        }

        public int Width { get; }

        public int Height { get; }

        public (byte R, byte G, byte B, byte A) GetPixel(int x, int y)
        {
            var offset = ((y * Width) + x) * 4;
            return (pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]);
        }

        public void SetData(ReadOnlySpan<byte> rgba8Pixels)
            => SetData(new RectangleI(0, 0, Width, Height), rgba8Pixels);

        public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
        {
            TextureValidation.ValidateUpload(Width, Height, region, rgba8Pixels.Length);

            var srcRowBytes = region.Width * 4;

            for (var y = 0; y < region.Height; y++)
            {
                var dstOffset = (((region.Y + y) * Width) + region.X) * 4;
                rgba8Pixels.Slice(y * srcRowBytes, srcRowBytes).CopyTo(pixels.AsSpan(dstOffset, srcRowBytes));
            }
        }

        public void Dispose()
        {
        }
    }
}
