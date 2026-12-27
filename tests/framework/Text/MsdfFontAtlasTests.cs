using System.Numerics;
using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Decoding;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using kajarlabs.Framework.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Text;

public sealed class MsdfFontAtlasTests
{
    private const string fixture_prefix = "kajarlabs.Framework.Tests.Text.Fixtures";
    private const float float_tolerance = 1e-5f;

    [Fact]
    public void LoadsBottomOriginMsdfFixtureWithExactMetricsUvsKerningAndRuneLookup()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);

        using var atlas = MsdfFontAtlas.TryLoad(renderer, resources, "compact-msdf");

        Assert.NotNull(atlas);
        Assert.Equal(GlyphAtlasKind.Msdf, atlas.Kind);
        Assert.Equal(new MsdfRenderParameters(4f, 64, 64), atlas.RenderParameters);
        Assert.Equal(64, atlas.Texture.Width);
        Assert.Equal(64, atlas.Texture.Height);
        Assert.Equal(6, atlas.GlyphCount); // ' ', '!', 'A', 'V', 'g', U+1F600 (.notdef has index only)
        Assert.Equal(2, atlas.KerningPairCount); // zero-advance ('A', 'A') omitted

        Assert.Equal(0.95f, atlas.Metrics.Ascender, float_tolerance);
        Assert.Equal(-0.25f, atlas.Metrics.Descender, float_tolerance);
        Assert.Equal(1.2f, atlas.Metrics.LineHeight, float_tolerance);
        Assert.Equal(-0.1f, atlas.Metrics.UnderlinePosition, float_tolerance);
        Assert.Equal(0.05f, atlas.Metrics.UnderlineThickness, float_tolerance);

        // 'A' (yOrigin = bottom): planeBounds=(0.02, 0.0, 0.64, 0.72), atlasBounds=(2, 2, 26, 30) on 64x64
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 32f, out var glyphA));
        Assert.Same(atlas.Texture, glyphA.Texture);
        Assert.Equal(GlyphAtlasKind.Msdf, glyphA.Kind);
        Assert.Equal(atlas.RenderParameters, glyphA.MsdfParameters);
        Assert.True(glyphA.Metrics.HasVisualBounds);
        Assert.Equal(0.666f, glyphA.Metrics.XAdvance, float_tolerance);
        Assert.Equal(0.02f, glyphA.Metrics.Offset.X, float_tolerance);
        Assert.Equal(-0.72f, glyphA.Metrics.Offset.Y, float_tolerance);
        Assert.Equal(0.62f, glyphA.Metrics.Size.X, float_tolerance);
        Assert.Equal(0.72f, glyphA.Metrics.Size.Y, float_tolerance);
        Assert.Equal(2f / 64f, glyphA.Metrics.TextureCoords.X, float_tolerance);
        Assert.Equal((64f - 30f) / 64f, glyphA.Metrics.TextureCoords.Y, float_tolerance);
        Assert.Equal(24f / 64f, glyphA.Metrics.TextureCoords.Width, float_tolerance);
        Assert.Equal(28f / 64f, glyphA.Metrics.TextureCoords.Height, float_tolerance);
        Assert.Equal(0, glyphA.Metrics.PageIndex);

        // 'g' with descender below baseline: planeBounds=(0.03, -0.22, 0.52, 0.52) -> Offset.Y = -0.52, Size.Y = 0.74
        Assert.True(atlas.TryGetGlyph(new Rune('g'), 16f, out var glyphG));
        Assert.Equal(0.03f, glyphG.Metrics.Offset.X, float_tolerance);
        Assert.Equal(-0.52f, glyphG.Metrics.Offset.Y, float_tolerance);
        Assert.Equal(0.49f, glyphG.Metrics.Size.X, float_tolerance);
        Assert.Equal(0.74f, glyphG.Metrics.Size.Y, float_tolerance);
        Assert.Equal(32f / 64f, glyphG.Metrics.TextureCoords.X, float_tolerance);
        Assert.Equal((64f - 62f) / 64f, glyphG.Metrics.TextureCoords.Y, float_tolerance);
        Assert.Equal(18f / 64f, glyphG.Metrics.TextureCoords.Width, float_tolerance);
        Assert.Equal(28f / 64f, glyphG.Metrics.TextureCoords.Height, float_tolerance);

        // Whitespace glyph (' '): no texture or visual bounds, preserves advance.
        Assert.True(atlas.TryGetGlyph(new Rune(' '), 16f, out var glyphSpace));
        Assert.Null(glyphSpace.Texture);
        Assert.False(glyphSpace.Metrics.HasVisualBounds);
        Assert.Equal(RectangleF.EMPTY, glyphSpace.Metrics.TextureCoords);
        Assert.Equal(Vector2.Zero, glyphSpace.Metrics.Offset);
        Assert.Equal(Vector2.Zero, glyphSpace.Metrics.Size);
        Assert.Equal(0.25f, glyphSpace.Metrics.XAdvance, float_tolerance);

        // Supplementary non-BMP Rune (U+1F600, UTF-16 surrogate pair).
        Assert.True(atlas.TryGetGlyph(new Rune(0x1F600), 48f, out var glyphEmoji));
        Assert.Same(atlas.Texture, glyphEmoji.Texture);
        Assert.Equal(1.0f, glyphEmoji.Metrics.XAdvance, float_tolerance);
        Assert.Equal(-0.8f, glyphEmoji.Metrics.Offset.Y, float_tolerance);
        Assert.Equal(0.9f, glyphEmoji.Metrics.Size.Y, float_tolerance);

        // Explicit .notdef fallback glyph (index: 0).
        Assert.True(atlas.TryGetFallbackGlyph(24f, out var fallback));
        Assert.Same(atlas.Texture, fallback.Texture);
        Assert.Equal(0.6f, fallback.Metrics.XAdvance, float_tolerance);
        Assert.Equal(-0.7f, fallback.Metrics.Offset.Y, float_tolerance);

        // Missing glyph returns false and leaves out param default.
        Assert.False(atlas.TryGetGlyph(new Rune('Z'), 16f, out var missing));
        Assert.Equal(default, missing);

        // Kerning pairs.
        Assert.Equal(-0.05f, atlas.GetKerning(new Rune('A'), new Rune('V')), float_tolerance);
        Assert.Equal(-0.04f, atlas.GetKerning(new Rune('V'), new Rune('A')), float_tolerance);
        Assert.Equal(0f, atlas.GetKerning(new Rune('A'), new Rune('A')), float_tolerance);
        Assert.Equal(0f, atlas.GetKerning(new Rune('A'), new Rune('g')), float_tolerance);
    }

    [Fact]
    public async Task LoadsTopOriginMtsdfFixtureAsyncWithEmNormalizationAndReplacementFallback()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);

        // Also verifies explicit .json / .png suffix handling on basePath.
        using var atlas = await MsdfFontAtlas.TryLoadAsync(
            renderer,
            resources,
            "compact-mtsdf-top.json",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(atlas);
        Assert.Equal(new MsdfRenderParameters(6f, 64, 32), atlas.RenderParameters);
        Assert.Equal(0.9f, atlas.Metrics.Ascender, float_tolerance);
        Assert.Equal(-0.25f, atlas.Metrics.Descender, float_tolerance);
        Assert.Equal(1.25f, atlas.Metrics.LineHeight, float_tolerance);
        Assert.Equal(-0.12f, atlas.Metrics.UnderlinePosition, float_tolerance);
        Assert.Equal(0.06f, atlas.Metrics.UnderlineThickness, float_tolerance);

        // 'A' (yOrigin = top, emSize = 1000): planeBounds=(25, -700, 625, 0), atlasBounds=(4, 4, 28, 28) on 64x32
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 20f, out var glyphA));
        Assert.Equal(0.65f, glyphA.Metrics.XAdvance, float_tolerance);
        Assert.Equal(0.025f, glyphA.Metrics.Offset.X, float_tolerance);
        Assert.Equal(-0.7f, glyphA.Metrics.Offset.Y, float_tolerance);
        Assert.Equal(0.6f, glyphA.Metrics.Size.X, float_tolerance);
        Assert.Equal(0.7f, glyphA.Metrics.Size.Y, float_tolerance);
        Assert.Equal(4f / 64f, glyphA.Metrics.TextureCoords.X, float_tolerance);
        Assert.Equal(4f / 32f, glyphA.Metrics.TextureCoords.Y, float_tolerance);
        Assert.Equal(24f / 64f, glyphA.Metrics.TextureCoords.Width, float_tolerance);
        Assert.Equal(24f / 32f, glyphA.Metrics.TextureCoords.Height, float_tolerance);

        // 'g' descender under yOrigin = top: planeBounds=(30, -500, 530, 200) -> Offset.Y = -0.5, Size.Y = 0.7
        Assert.True(atlas.TryGetGlyph(new Rune('g'), 20f, out var glyphG));
        Assert.Equal(-0.5f, glyphG.Metrics.Offset.Y, float_tolerance);
        Assert.Equal(0.7f, glyphG.Metrics.Size.Y, float_tolerance);

        // U+FFFD replacement glyph automatically selected as fallback when no .notdef is present.
        Assert.True(atlas.TryGetFallbackGlyph(20f, out var fallback));
        Assert.Equal(0.6f, fallback.Metrics.XAdvance, float_tolerance);

        // Em-normalized kerning (-25 / 1000 = -0.025).
        Assert.Equal(-0.025f, atlas.GetKerning(new Rune('A'), new Rune('g')), float_tolerance);

        // Loading with .png suffix resolves the same paired .json + .png resources.
        using var fromPngSuffix = MsdfFontAtlas.TryLoad(renderer, resources, "compact-mtsdf-top.png");
        Assert.NotNull(fromPngSuffix);
        Assert.Equal(atlas.GlyphCount, fromPngSuffix.GlyphCount);
    }

    [Fact]
    public void SupportsUtf8BomAndAtlasWithoutFallbackOrKerning()
    {
        using var renderer = new NullRenderer(640, 480);
        using var embedded = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        var pngBytes = embedded.GetBytes("compact-msdf.png")!;

        const string json = """
        {
          "atlas": { "type": "msdf", "distanceRange": 4, "width": 64, "height": 64 },
          "metrics": { "lineHeight": 1.2, "ascender": 0.9, "descender": -0.2 },
          "glyphs": [
            { "unicode": 65, "advance": 0.6, "planeBounds": { "left": 0, "bottom": 0, "right": 0.6, "top": 0.7 }, "atlasBounds": { "left": 0, "bottom": 0, "right": 16, "top": 16 } }
          ]
        }
        """;

        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var withBom = new byte[3 + jsonBytes.Length];
        withBom[0] = 0xEF;
        withBom[1] = 0xBB;
        withBom[2] = 0xBF;
        jsonBytes.CopyTo(withBom, 3);

        using var atlas = MsdfFontAtlas.TryLoad(renderer, withBom, pngBytes);
        Assert.NotNull(atlas);
        Assert.False(atlas.TryGetFallbackGlyph(16f, out _));
        Assert.Equal(0, atlas.KerningPairCount);
        Assert.Equal(0f, atlas.GetKerning(new Rune('A'), new Rune('A')));
    }

    [Fact]
    public void GlyphLookupAndKerningQueriesAllocateZeroBytesInSteadyState()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        using var atlas = MsdfFontAtlas.TryLoad(renderer, resources, "compact-msdf")!;

        var runeA = new Rune('A');
        var runeV = new Rune('V');
        var runeMissing = new Rune('Z');

        // Warm up JIT before measuring.
        for (var i = 0; i < 16; i++)
        {
            _ = atlas.TryGetGlyph(runeA, 24f, out _);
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
    public async Task HandlesMissingResourcesAndCancellationCleanly()
    {
        using var renderer = new NullRenderer(640, 480);
        using var embedded = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        using var mem = new MemoryResourceProvider();
        mem.Add("only-json.json", embedded.GetBytes("compact-msdf.json")!);
        mem.Add("only-png.png", embedded.GetBytes("compact-msdf.png")!);

        Assert.Null(MsdfFontAtlas.TryLoad(renderer, mem, "missing-font"));
        Assert.Null(MsdfFontAtlas.TryLoad(renderer, mem, "only-json"));
        Assert.Null(MsdfFontAtlas.TryLoad(renderer, mem, "only-png"));
        Assert.Null(MsdfFontAtlas.TryLoad(renderer, mem, "   "));
        Assert.Null(MsdfFontAtlas.TryLoad(renderer, mem, ".json"));
        Assert.Null(await MsdfFontAtlas.TryLoadAsync(renderer, mem, "only-json", cancellationToken: TestContext.Current.CancellationToken));

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MsdfFontAtlas.TryLoadAsync(renderer, embedded, "compact-msdf", cancellationToken: cts.Token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{not-json")]
    [InlineData("[]")]
    [InlineData("""{"atlas":{"type":"sdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":0,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64,"yOrigin":"left"},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":0.2},"glyphs":[]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"glyphs":[]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[{"unicode":55296,"advance":0.5}]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[{"unicode":65,"advance":0.5,"planeBounds":{"left":0,"bottom":0,"right":0.5,"top":0.5}}]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[{"unicode":65,"advance":0.5,"planeBounds":{"left":0,"bottom":0,"right":0.5,"top":0.5},"atlasBounds":{"left":0,"bottom":0,"right":128,"top":16}}]}""")]
    [InlineData("""{"atlas":{"type":"msdf","distanceRange":4,"width":64,"height":64},"metrics":{"lineHeight":1.2,"ascender":0.9,"descender":-0.2},"glyphs":[{"unicode":65,"advance":0.5},{"unicode":65,"advance":0.6}]}""")]
    public void RejectsMalformedMetadataCleanlyAndLogsError(string badJson)
    {
        using var renderer = new NullRenderer(640, 480);
        using var embedded = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        var pngBytes = embedded.GetBytes("compact-msdf.png")!;
        using var loggerProvider = new CapturingLoggerProvider();
        var logger = loggerProvider.CreateLogger("MsdfTest");

        var atlas = MsdfFontAtlas.TryLoad(renderer, Encoding.UTF8.GetBytes(badJson), pngBytes, logger);

        Assert.Null(atlas);
        Assert.Contains(loggerProvider.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public void RejectsCorruptPngAndDimensionMismatchWithoutLeakingGpuTextures()
    {
        var fakeWindow = new nint(0x4100);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var embedded = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        var msdfJson = embedded.GetBytes("compact-msdf.json")!; // expects 64x64
        var mtsdfPng = embedded.GetBytes("compact-mtsdf-top.png")!; // actual 64x32

        using var loggerProvider = new CapturingLoggerProvider();
        var logger = loggerProvider.CreateLogger("MsdfTest");

        // Corrupt PNG bytes.
        Assert.Null(MsdfFontAtlas.TryLoad(gpuRenderer, msdfJson, [0x00, 0x01, 0x02, 0x03], logger));
        Assert.Equal(1, gpuRenderer.TextureManager!.LiveTextureCount); // Only WhitePixel.

        // Valid PNG whose dimensions do not match metadata (64x32 vs 64x64).
        Assert.Null(MsdfFontAtlas.TryLoad(gpuRenderer, msdfJson, mtsdfPng, logger));
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);
        Assert.Equal(2, loggerProvider.Entries.Count);
    }

    [Fact]
    public void DisposesOwnedGpuTextureDeterministicallyAndRejectsPostDisposeAccess()
    {
        var fakeWindow = new nint(0x4200);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var resources = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        var atlas = MsdfFontAtlas.TryLoad(gpuRenderer, resources, "compact-msdf");

        Assert.NotNull(atlas);
        Assert.Equal(2, gpuRenderer.TextureManager!.LiveTextureCount); // WhitePixel + atlas texture.

        // Valid MSDF quad submission using resolved glyph.
        Assert.True(atlas.TryGetGlyph(new Rune('A'), 32f, out var glyphA));
        var msdfParams = glyphA.MsdfParameters;
        gpuRenderer.BeginFrame();
        gpuRenderer.DrawMsdfQuad(
            glyphA.Texture!,
            new RectangleF(10f, 10f, 32f, 32f),
            glyphA.Metrics.TextureCoords,
            Color4.WHITE,
            in msdfParams);
        gpuRenderer.EndFrame();
        Assert.Equal(1, gpuRenderer.LastFrameQuadCount);

        // Invalid fontSize rejected before disposal.
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryGetGlyph(new Rune('A'), 0f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryGetFallbackGlyph(-4f, out _));

        // First dispose marks the owned GPU texture disposed; second dispose is an idempotent no-op.
        atlas.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        atlas.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        // Frame 1 attaches the pending texture disposal to a fence; frame 2 collects the completed fence once.
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        Assert.Equal(1, backend.ReleasedTextureCount);

        // Post-dispose operations throw ObjectDisposedException.
        Assert.Throws<ObjectDisposedException>(() => _ = atlas.Texture);
        Assert.Throws<ObjectDisposedException>(() => atlas.TryGetGlyph(new Rune('A'), 16f, out _));
        Assert.Throws<ObjectDisposedException>(() => atlas.TryGetFallbackGlyph(16f, out _));
        Assert.Throws<ObjectDisposedException>(() => atlas.GetKerning(new Rune('A'), new Rune('V')));
    }

    [Fact]
    public void UploadFailureDisposesAllocatedTextureWithoutLeaking()
    {
        using var embedded = new AssemblyResourceProvider(typeof(MsdfFontAtlasTests).Assembly, fixture_prefix);
        var throwingRenderer = new ThrowingUploadRenderer();

        Assert.Throws<InvalidOperationException>(() =>
            MsdfFontAtlas.TryLoad(throwingRenderer, embedded, "compact-msdf"));

        Assert.Equal(1, throwingRenderer.CreatedCount);
        Assert.Equal(1, throwingRenderer.DisposedCount);
    }

    private sealed class TrackingGpuBackend : StubGpuBackend
    {
        public int ReleasedTextureCount { get; private set; }

        public override void ReleaseTexture(nint device, nint texture) => ReleasedTextureCount++;
    }

    private sealed class ThrowingUploadRenderer : IRenderer
    {
        public int CreatedCount { get; private set; }

        public int DisposedCount { get; private set; }

        public Viewport Viewport => new(new RectangleI(0, 0, 100, 100));

        public ITexture WhitePixel => throw new NotSupportedException();

        public int LastFrameDrawCallCount => 0;

        public int LastFrameQuadCount => 0;

        public ITexture CreateTexture(int width, int height)
        {
            CreatedCount++;
            return new ThrowingTexture(width, height, () => DisposedCount++);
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

    private sealed class ThrowingTexture : ITexture
    {
        private readonly Action onDispose;

        public ThrowingTexture(int width, int height, Action onDispose)
        {
            Width = width;
            Height = height;
            this.onDispose = onDispose;
        }

        public int Width { get; }

        public int Height { get; }

        public void SetData(ReadOnlySpan<byte> rgba8Pixels)
            => throw new InvalidOperationException("Simulated GPU upload failure.");

        public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
            => throw new InvalidOperationException("Simulated GPU upload failure.");

        public void Dispose() => onDispose();
    }
}
