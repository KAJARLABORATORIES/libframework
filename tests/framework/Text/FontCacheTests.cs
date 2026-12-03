using System.Numerics;
using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using kajarlabs.Framework.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Text;

public sealed class FontCacheTests : IDisposable
{
    private const string text_fixtures_prefix = "kajarlabs.Framework.Tests.Text.Fixtures";
    private const float float_tolerance = 1e-4f;
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "kajarlabs-fontcache-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
            Directory.Delete(tempDir, recursive: true);
    }

    [Fact]
    public void BuiltInInterFamilyLoadsLazilySupportsAllEighteenFacesAndDefaultAlias()
    {
        var fakeWindow = new nint(0x4600);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var emptyResources = new MemoryResourceProvider();
        var cache = new FontCache(gpuRenderer, emptyResources);

        // Lazy registration: zero GPU textures allocated until a face is actually queried.
        Assert.Equal("Inter", cache.DefaultFamily);
        Assert.Equal(0, cache.LoadedAtlasCount);
        Assert.Equal(1, gpuRenderer.TextureManager!.LiveTextureCount); // WhitePixel only.
        Assert.False(cache.TryGetCached("Inter", out _));

        // Default usage and "Default" family alias both resolve to Inter Regular and allocate 1 GPU texture.
        var regular = cache.GetAtlas(FontUsage.DEFAULT);
        Assert.NotNull(regular);
        Assert.Equal(GlyphAtlasKind.Msdf, regular.Kind);
        Assert.Same(regular, cache.GetAtlas(new FontUsage("Default", 20f)));
        Assert.Same(regular, cache.GetAtlas(new FontUsage("INTER", 24f, "regular")));
        Assert.True(cache.TryGetCached("Inter", out var cachedRegular));
        Assert.Same(regular, cachedRegular);
        Assert.Equal(1, cache.LoadedAtlasCount);
        Assert.Equal(2, gpuRenderer.TextureManager.LiveTextureCount);

        // Verify Basic Latin, Latin-1 Supplement, common typography punctuation, and .notdef fallback.
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('A'), out var glyphA));
        Assert.NotNull(glyphA.Texture);
        Assert.Equal(GlyphAtlasKind.Msdf, glyphA.Kind);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('é'), out var glyphAccented));
        Assert.NotNull(glyphAccented.Texture);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('…'), out var glyphEllipsis));
        Assert.NotNull(glyphEllipsis.Texture);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('—'), out var glyphEmDash));
        Assert.NotNull(glyphEmDash.Texture);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('–'), out var glyphEnDash));
        Assert.NotNull(glyphEnDash.Texture);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('•'), out var glyphBullet));
        Assert.NotNull(glyphBullet.Texture);
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune(' '), out var glyphSpace));
        Assert.Null(glyphSpace.Texture);
        Assert.True(glyphSpace.Metrics.XAdvance > 0f);

        // Unmapped emoji falls back to Inter's .notdef glyph.
        Assert.True(cache.TryGetGlyph(FontUsage.DEFAULT, new Rune(0x1F600), out var notdefGlyph));
        Assert.NotNull(notdefGlyph.Texture);
        Assert.True(notdefGlyph.Metrics.HasVisualBounds);

        // Materialize all 18 Inter faces (9 weights x Regular/Italic).
        string[] weights =
        [
            "Thin",
            "ExtraLight",
            "Light",
            "Regular",
            "Medium",
            "SemiBold",
            "Bold",
            "ExtraBold",
            "Black",
        ];

        var distinctAtlases = new HashSet<IFontAtlas>(ReferenceEqualityComparer.Instance);

        foreach (var weight in weights)
        {
            var upright = cache.GetAtlas(new FontUsage("Inter", 16f, weight, italic: false));
            var italic = cache.GetAtlas(new FontUsage("Inter", 16f, weight, italic: true));

            Assert.NotNull(upright);
            Assert.NotNull(italic);
            Assert.True(distinctAtlases.Add(upright));
            Assert.True(distinctAtlases.Add(italic));
        }

        Assert.Equal(18, distinctAtlases.Count);
        Assert.Equal(18, cache.LoadedAtlasCount);
        Assert.Equal(19, gpuRenderer.TextureManager.LiveTextureCount); // WhitePixel + 18 Inter faces.

        // Dispose releases all 18 GPU textures cleanly.
        cache.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        Assert.Equal(18, backend.ReleasedTextureCount);
    }

    [Fact]
    public async Task LoadsMsdfAndTrueTypeFromEmbeddedAndDiskResourcesAndHandlesMissingAssets()
    {
        var storage = new FileSystemStorage(tempDir);
        writeEmbeddedFixtureToDisk(storage, "disk-font.ttf", "compact-test.ttf");

        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        using var disk = new StorageResourceProvider(storage);
        using var composite = new CompositeResourceProvider();
        composite.AddProvider(embedded, leaveOpen: true);
        composite.AddProvider(disk, leaveOpen: true);

        using var renderer = new NullRenderer(640, 480);
        using var loggerProvider = new CapturingLoggerProvider();
        using var cache = new FontCache(renderer, composite, loggerProvider.CreateLogger("FontCacheTest"), registerBuiltInFonts: false);

        var msdf = cache.LoadMsdf("CompactMsdf", "compact-msdf");
        Assert.NotNull(msdf);
        Assert.Equal(GlyphAtlasKind.Msdf, msdf.Kind);

        // Re-loading the exact same face/source returns the cached atlas without re-loading.
        Assert.Same(msdf, cache.LoadMsdf("compactmsdf", "compact-msdf.json"));
        Assert.Same(msdf, await cache.LoadMsdfAsync("CompactMsdf", "compact-msdf.png", cancellationToken: TestContext.Current.CancellationToken));

        var ttf = await cache.LoadTrueTypeAsync(
            "DiskTtf",
            "disk-font",
            weight: "Bold",
            pageWidth: 64,
            pageHeight: 64,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(ttf);
        Assert.Equal(GlyphAtlasKind.Rasterized, ttf.Kind);
        Assert.Same(ttf, cache.LoadTrueType("DiskTtf", "disk-font", weight: "Bold", pageWidth: 64, pageHeight: 64));

        Assert.True(cache.TryGetGlyph(new FontUsage("CompactMsdf", 24f), new Rune('A'), out var msdfA));
        Assert.Equal(GlyphAtlasKind.Msdf, msdfA.Kind);
        Assert.Equal(-0.05f, cache.GetKerning(new FontUsage("CompactMsdf", 24f), new Rune('A'), new Rune('V')), float_tolerance);

        Assert.True(cache.TryGetGlyph(new FontUsage("DiskTtf", 24f, "Bold"), new Rune('A'), out var ttfA));
        Assert.Equal(GlyphAtlasKind.Rasterized, ttfA.Kind);
        Assert.Equal(-0.06f, cache.GetKerning(new FontUsage("DiskTtf", 24f, "Bold"), new Rune('A'), new Rune('V')), float_tolerance);

        // Missing resources fail cleanly and return null.
        Assert.Null(cache.LoadMsdf("Missing", "no-such-msdf"));
        Assert.Null(cache.LoadMsdf("Missing", "   "));
        Assert.Null(cache.LoadTrueType("Missing", "no-such-ttf"));
        Assert.Null(cache.LoadTrueType("Missing", "   "));
        Assert.Null(await cache.LoadMsdfAsync("Missing", "no-such-msdf", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(await cache.LoadTrueTypeAsync("Missing", "no-such-ttf", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ResolvesStyleFallbackOrderedFallbackChainDefaultFamilyAndNotdefInOrder()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new MemoryResourceProvider();
        using var cache = new FontCache(renderer, resources, registerBuiltInFonts: false);

        var texPrimaryRegular = renderer.CreateTexture(8, 8);
        var texPrimaryBold = renderer.CreateTexture(8, 8);
        var texGreek = renderer.CreateTexture(8, 8);
        var texEmoji = renderer.CreateTexture(8, 8);
        var texDefault = renderer.CreateTexture(8, 8);

        var primaryRegular = new StubFontAtlas(texPrimaryRegular, [new('A')], hasFallback: true);
        var primaryBold = new StubFontAtlas(texPrimaryBold, [new('A'), new('B')], hasFallback: true);
        var greekFallback = new StubFontAtlas(texGreek, [new('Ω')], hasFallback: true);
        var emojiFallback = new StubFontAtlas(texEmoji, [new(0x1F600)], hasFallback: false);
        var defaultAtlas = new StubFontAtlas(texDefault, [new('?')], hasFallback: true);

        cache.Register("Primary", primaryRegular);
        cache.Register("Primary", primaryBold, weight: "Bold");
        cache.Register("Greek", greekFallback);
        cache.Register("Emoji", emojiFallback);
        cache.Register("AppDefault", defaultAtlas);

        cache.SetDefaultFamily("AppDefault");
        cache.AddFallback("Greek");
        cache.AddFallback("Emoji");
        cache.AddFallback("Greek"); // Duplicate ignored.

        Assert.Equal("AppDefault", cache.DefaultFamily);
        Assert.Throws<ArgumentException>(() => cache.SetDefaultFamily("Default"));

        // Intra-family fallback: (Primary, Bold, Italic=true) -> (Primary, Bold, Italic=false).
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f, "Bold", italic: true), new Rune('B'), out var glyphB));
        Assert.Same(texPrimaryBold, unwrapTexture(glyphB.Texture));

        // Intra-family fallback: (Primary, Black, Italic=true) -> (Primary, Regular, Italic=false).
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f, "Black", italic: true), new Rune('A'), out var glyphA));
        Assert.Same(texPrimaryRegular, unwrapTexture(glyphA.Texture));

        // Cross-family fallback chain: primary -> Greek -> Emoji -> DefaultFamily -> Primary's .notdef.
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune('Ω'), out var glyphOmega));
        Assert.Same(texGreek, unwrapTexture(glyphOmega.Texture));

        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune(0x1F600), out var glyphEmoji));
        Assert.Same(texEmoji, unwrapTexture(glyphEmoji.Texture));

        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune('?'), out var glyphQuestion));
        Assert.Same(texDefault, unwrapTexture(glyphQuestion.Texture));

        // Missing from all atlases -> resolves .notdef from the first available atlas in order (Primary).
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune('Ж'), out var fallbackGlyph));
        Assert.Same(texPrimaryRegular, unwrapTexture(fallbackGlyph.Texture));

        // Removing a fallback skips it in subsequent lookups.
        Assert.True(cache.RemoveFallback("Greek"));
        Assert.False(cache.RemoveFallback("Greek"));
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune('Ω'), out var omegaFallsToNotdef));
        Assert.Same(texPrimaryRegular, unwrapTexture(omegaFallsToNotdef.Texture));

        // ClearFallbacks removes remaining fallback entries.
        cache.ClearFallbacks();
        Assert.True(cache.TryGetGlyph(new FontUsage("Primary", 16f), new Rune(0x1F600), out var emojiFallsToNotdef));
        Assert.Same(texPrimaryRegular, unwrapTexture(emojiFallsToNotdef.Texture));
    }

    [Fact]
    public async Task ConcurrentLoadMsdfAsyncCoalescesIntoSingleLoadWithIsolatedCancellation()
    {
        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        var jsonBytes = embedded.GetBytes("compact-msdf.json")!;
        var pngBytes = embedded.GetBytes("compact-msdf.png")!;

        using var gated = new GatedMultiResourceProvider(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["brand.json"] = jsonBytes,
            ["brand.png"] = pngBytes,
        });

        using var renderer = new NullRenderer(640, 480);
        using var cache = new FontCache(renderer, gated, registerBuiltInFonts: false);

        using var cancelCts = new CancellationTokenSource();
        var ct = TestContext.Current.CancellationToken;

        var caller1 = cache.LoadMsdfAsync("Brand", "brand", cancellationToken: cancelCts.Token);
        await gated.FirstReadStarted.Task.WaitAsync(ct);

        var caller2 = cache.LoadMsdfAsync("BRAND", "brand.json", cancellationToken: ct);
        var caller3 = cache.LoadMsdfAsync("brand", "brand.png", cancellationToken: ct);
        var caller4 = cache.LoadMsdfAsync("Brand", "brand", cancellationToken: ct);

        await cancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => caller1);

        gated.ReleaseReads.TrySetResult();

        var results = await Task.WhenAll(caller2, caller3, caller4);

        Assert.NotNull(results[0]);
        Assert.Same(results[0], results[1]);
        Assert.Same(results[0], results[2]);
        Assert.Equal(1, gated.GetReadCount("brand.json"));
        Assert.Equal(1, gated.GetReadCount("brand.png"));
    }

    [Fact]
    public async Task ConcurrentLoadTrueTypeAsyncCoalescesAndDisposesIfClearedMidFlight()
    {
        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        var ttfBytes = embedded.GetBytes("compact-test.ttf")!;

        using var gated = new GatedMultiResourceProvider(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["custom.ttf"] = ttfBytes,
        });

        using var renderer = new NullRenderer(640, 480);
        using var cache = new FontCache(renderer, gated, registerBuiltInFonts: false);

        var ct = TestContext.Current.CancellationToken;

        // First verify concurrent coalescing into a single resource read.
        var load1 = cache.LoadTrueTypeAsync("CustomTtf", "custom.ttf", cancellationToken: ct);
        await gated.FirstReadStarted.Task.WaitAsync(ct);
        var load2 = cache.LoadTrueTypeAsync("CUSTOMTTF", "custom.ttf", cancellationToken: ct);

        gated.ReleaseReads.TrySetResult();
        var resolved = await Task.WhenAll(load1, load2);
        Assert.NotNull(resolved[0]);
        Assert.Same(resolved[0], resolved[1]);
        Assert.Equal(1, gated.GetReadCount("custom.ttf"));

        // Now verify Clear() racing with an in-flight load discards the stale loaded atlas without leaking it.
        using var gatedRace = new GatedMultiResourceProvider(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["race.ttf"] = ttfBytes,
        });
        using var raceCache = new FontCache(renderer, gatedRace, registerBuiltInFonts: false);

        var inFlightTask = raceCache.LoadTrueTypeAsync("RaceFont", "race.ttf", cancellationToken: ct);
        await gatedRace.FirstReadStarted.Task.WaitAsync(ct);

        raceCache.Clear();
        gatedRace.ReleaseReads.TrySetResult();

        var raceResult = await inFlightTask;
        Assert.Null(raceResult);
        Assert.Equal(0, raceCache.LoadedAtlasCount);
    }

    [Fact]
    public void ProtectsCachedAtlasAndTexturesFromCallerDisposeAndRespectsOwnershipFlag()
    {
        var fakeWindow = new nint(0x4700);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        using var cache = new FontCache(gpuRenderer, embedded, registerBuiltInFonts: false);

        var ownedAtlas = cache.LoadMsdf("Protected", "compact-msdf");
        Assert.NotNull(ownedAtlas);
        Assert.Equal(2, gpuRenderer.TextureManager!.LiveTextureCount);

        Assert.True(cache.TryGetGlyph(new FontUsage("Protected", 24f), new Rune('A'), out var glyphA));
        Assert.NotNull(glyphA.Texture);

        // Caller Dispose on cached atlas and resolved glyph texture are safe no-ops; SetData is rejected.
        ownedAtlas.Dispose();
        glyphA.Texture.Dispose();
        Assert.Throws<NotSupportedException>(() => glyphA.Texture.SetData(new byte[64 * 64 * 4]));
        Assert.Equal(2, gpuRenderer.TextureManager.LiveTextureCount);

        // Protected glyph texture unwraps cleanly inside SdlGpuRenderer.DrawMsdfQuad.
        var msdfParams = glyphA.MsdfParameters;
        gpuRenderer.BeginFrame();
        gpuRenderer.DrawMsdfQuad(glyphA.Texture, new RectangleF(0f, 0f, 24f, 24f), glyphA.Metrics.TextureCoords, Color4.WHITE, in msdfParams);
        gpuRenderer.EndFrame();
        Assert.Equal(1, gpuRenderer.LastFrameQuadCount);

        // Non-owned atlas registered with takeOwnership: false is NOT disposed when removed or cleared.
        var externalTex = gpuRenderer.CreateTexture(8, 8);
        using var externalAtlas = new StubFontAtlas(externalTex, [new('X')], hasFallback: false);
        cache.Register("External", externalAtlas, takeOwnership: false);
        Assert.True(cache.Remove("External"));
        Assert.False(externalAtlas.IsDisposed);

        // Removing the owned MSDF face disposes its underlying GPU texture.
        Assert.True(cache.Remove("Protected"));
        Assert.False(cache.Remove("Protected"));
        Assert.Equal(2, gpuRenderer.TextureManager.LiveTextureCount); // WhitePixel + still-alive externalTex.
    }

    [Fact]
    public void SteadyStateLookupsFallbacksAndKerningAllocateZeroBytes()
    {
        using var renderer = new NullRenderer(640, 480);
        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        using var cache = new FontCache(renderer, embedded, registerBuiltInFonts: false);

        Assert.NotNull(cache.LoadMsdf("Primary", "compact-msdf"));
        Assert.NotNull(cache.LoadTrueType("Fallback", "compact-test"));
        cache.AddFallback("Fallback");

        var primaryFont = new FontUsage("Primary", 24f);
        var runeA = new Rune('A');
        var runeV = new Rune('V');
        var runeMissing = new Rune('Z');

        // Warm up JIT and glyph caches.
        for (var i = 0; i < 16; i++)
        {
            _ = cache.GetAtlas(primaryFont);
            _ = cache.TryGetGlyph(primaryFont, runeA, out _);
            _ = cache.TryGetGlyph(primaryFont, runeMissing, out _);
            _ = cache.GetKerning(primaryFont, runeA, runeV);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        var totalKerning = 0f;

        for (var i = 0; i < 1000; i++)
        {
            Assert.NotNull(cache.GetAtlas(primaryFont));
            Assert.True(cache.TryGetGlyph(primaryFont, runeA, out _));
            Assert.True(cache.TryGetGlyph(primaryFont, runeMissing, out _)); // .notdef fallback
            totalKerning += cache.GetKerning(primaryFont, runeA, runeV);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(totalKerning < 0f);
    }

    [Fact]
    public void ClearAndDisposeReleaseAllOwnedAtlasesAndRejectPostDisposeAccess()
    {
        var fakeWindow = new nint(0x4800);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        var cache = new FontCache(gpuRenderer, embedded, registerBuiltInFonts: true);

        Assert.NotNull(cache.GetAtlas(FontUsage.DEFAULT));
        Assert.NotNull(cache.LoadMsdf("Extra", "compact-msdf"));
        Assert.Equal(2, cache.LoadedAtlasCount);
        Assert.Equal(3, gpuRenderer.TextureManager!.LiveTextureCount);

        cache.Clear();
        Assert.Equal(0, cache.LoadedAtlasCount);
        Assert.Null(cache.GetAtlas(FontUsage.DEFAULT));
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        Assert.NotNull(cache.LoadMsdf("AfterClear", "compact-msdf"));
        Assert.Equal(2, gpuRenderer.TextureManager.LiveTextureCount);

        cache.Dispose();
        cache.Dispose(); // Idempotent.
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        Assert.Equal(3, backend.ReleasedTextureCount);

        Assert.Throws<ObjectDisposedException>(() => cache.GetAtlas(FontUsage.DEFAULT));
        Assert.Throws<ObjectDisposedException>(() => cache.TryGetGlyph(FontUsage.DEFAULT, new Rune('A'), out _));
        Assert.Throws<ObjectDisposedException>(() => cache.GetKerning(FontUsage.DEFAULT, new Rune('A'), new Rune('V')));
        Assert.Throws<ObjectDisposedException>(() => cache.LoadMsdf("X", "compact-msdf"));
        Assert.Throws<ObjectDisposedException>(() => cache.LoadTrueType("X", "compact-test"));
        Assert.Throws<ObjectDisposedException>(() => cache.AddFallback("X"));
        Assert.Throws<ObjectDisposedException>(() => cache.Clear());
    }

    private static ITexture? unwrapTexture(ITexture? texture)
    {
        while (texture is ITextureWrapper wrapper)
            texture = wrapper.Underlying;

        return texture;
    }

    private static void writeEmbeddedFixtureToDisk(Storage storage, string relativePath, string fixtureName)
    {
        using var embedded = new AssemblyResourceProvider(typeof(FontCacheTests).Assembly, text_fixtures_prefix);
        var bytes = embedded.GetBytes(fixtureName)
            ?? throw new InvalidOperationException($"Missing embedded test fixture '{fixtureName}'.");

        using var output = storage.GetStream(relativePath, FileAccess.Write, FileMode.Create);
        output.Write(bytes, 0, bytes.Length);
    }

    private sealed class TrackingGpuBackend : StubGpuBackend
    {
        public int ReleasedTextureCount { get; private set; }

        public override void ReleaseTexture(nint device, nint texture) => ReleasedTextureCount++;
    }

    private sealed class StubFontAtlas : IFontAtlas
    {
        private readonly ITexture texture;
        private readonly HashSet<int> codepoints;
        private readonly bool hasFallback;

        public StubFontAtlas(ITexture texture, IEnumerable<Rune> supportedCodepoints, bool hasFallback)
        {
            this.texture = texture;
            codepoints = [.. supportedCodepoints.Select(r => r.Value)];
            this.hasFallback = hasFallback;
        }

        public bool IsDisposed { get; private set; }

        public GlyphAtlasKind Kind => GlyphAtlasKind.Rasterized;

        public FontMetrics Metrics => new(0.8f, -0.2f, 1.2f);

        public bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            if (codepoints.Contains(codepoint.Value))
            {
                glyph = new ResolvedGlyph(
                    new GlyphMetrics(new RectangleF(0f, 0f, 0.5f, 0.5f), new Vector2(0f, -0.7f), new Vector2(0.5f, 0.7f), 0.6f),
                    texture,
                    GlyphAtlasKind.Rasterized);
                return true;
            }

            glyph = default;
            return false;
        }

        public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            if (hasFallback)
            {
                glyph = new ResolvedGlyph(
                    new GlyphMetrics(new RectangleF(0.5f, 0f, 0.5f, 0.5f), new Vector2(0f, -0.7f), new Vector2(0.5f, 0.7f), 0.6f),
                    texture,
                    GlyphAtlasKind.Rasterized);
                return true;
            }

            glyph = default;
            return false;
        }

        public float GetKerning(Rune left, Rune right)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return 0f;
        }

        public void Dispose()
        {
            if (IsDisposed)
                return;

            IsDisposed = true;
            texture.Dispose();
        }
    }

    private sealed class GatedMultiResourceProvider : IResourceProvider
    {
        private readonly Dictionary<string, byte[]> files;
        private readonly Dictionary<string, int> readCounts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Lock countLock = new();

        public GatedMultiResourceProvider(Dictionary<string, byte[]> files)
        {
            this.files = files;
        }

        public TaskCompletionSource FirstReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseReads { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int GetReadCount(string name)
        {
            lock (countLock)
                return readCounts.TryGetValue(name, out var count) ? count : 0;
        }

        public Stream? GetStream(string name)
            => files.TryGetValue(name, out var bytes) ? new MemoryStream(bytes, writable: false) : null;

        public byte[]? GetBytes(string name)
            => files.TryGetValue(name, out var bytes) ? bytes : null;

        public async Task<byte[]?> GetBytesAsync(string name, CancellationToken cancellationToken = default)
        {
            if (!files.TryGetValue(name, out var bytes))
                return null;

            lock (countLock)
                readCounts[name] = readCounts.TryGetValue(name, out var c) ? c + 1 : 1;

            FirstReadStarted.TrySetResult();
            await ReleaseReads.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return bytes;
        }

        public bool Exists(string name) => files.ContainsKey(name);

        public IEnumerable<string> GetAvailableResources() => files.Keys;

        public void Dispose()
        {
        }
    }
}
