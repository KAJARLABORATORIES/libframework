using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class TextRenderingChecks
{
    public static void Run()
    {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<FontMetrics>()
            || RuntimeHelpers.IsReferenceOrContainsReferences<GlyphMetrics>())
        {
            throw new InvalidOperationException("FontMetrics and GlyphMetrics must remain unmanaged-compatible under NativeAOT.");
        }

        var defaultFont = FontUsage.DEFAULT;
        var boldFont = defaultFont.With(size: 24f, weight: "Bold", italic: true);

        if (defaultFont != default
            || boldFont != new FontUsage("inter", 24f, "bold", italic: true))
        {
            throw new InvalidOperationException("FontUsage equality or With() check failed under NativeAOT.");
        }

        using var embeddedTex = new AssemblyResourceProvider(
            typeof(TextRenderingChecks).Assembly,
            "kajarlabs.Framework.Samples.AotSmoke.Resources.Textures");
        var smokePng = embeddedTex.GetBytes("smoke-rgba.png")
            ?? throw new InvalidOperationException("Missing embedded smoke-rgba.png fixture in aot-smoke.");

        const string smoke_msdf_json = """
        {
          "atlas": { "type": "msdf", "distanceRange": 4, "width": 2, "height": 2, "yOrigin": "bottom" },
          "metrics": { "emSize": 1, "lineHeight": 1.2, "ascender": 0.9, "descender": -0.25 },
          "glyphs": [
            { "index": 0, "advance": 0.5, "planeBounds": { "left": 0, "bottom": 0, "right": 0.5, "top": 0.7 }, "atlasBounds": { "left": 0, "bottom": 0, "right": 1, "top": 1 } },
            { "unicode": 32, "advance": 0.25 },
            { "unicode": 65, "advance": 0.65, "planeBounds": { "left": 0.02, "bottom": 0, "right": 0.62, "top": 0.72 }, "atlasBounds": { "left": 0, "bottom": 1, "right": 1, "top": 2 } },
            { "unicode": 86, "advance": 0.65, "planeBounds": { "left": 0.02, "bottom": 0, "right": 0.62, "top": 0.72 }, "atlasBounds": { "left": 1, "bottom": 1, "right": 2, "top": 2 } },
            { "unicode": 128512, "advance": 1.0, "planeBounds": { "left": 0, "bottom": -0.1, "right": 1.0, "top": 0.8 }, "atlasBounds": { "left": 1, "bottom": 0, "right": 2, "top": 1 } }
          ],
          "kerning": [
            { "unicode1": 65, "unicode2": 86, "advance": -0.05 }
          ]
        }
        """;

        using var msdfResources = new MemoryResourceProvider();
        msdfResources.Add("smoke-msdf.json", Encoding.UTF8.GetBytes(smoke_msdf_json));
        msdfResources.Add("smoke-msdf.png", smokePng);

        using var phase8Host = new HeadlessGameHost();
        using var phase8Game = new Phase8MsdfSmokeGame(msdfResources);
        phase8Host.RunFrames(phase8Game, 3);

        if (!phase8Game.Verified || phase8Host.Renderer.LastFrameQuadCount < 1)
            throw new InvalidOperationException("Phase 8 core text types and MsdfFontAtlas check failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 8 core text types and MsdfFontAtlas verified under NativeAOT.");

        using var embeddedFonts = new AssemblyResourceProvider(
            typeof(TextRenderingChecks).Assembly,
            "kajarlabs.Framework.Samples.AotSmoke.Resources.Fonts");

        using var phase8RasterHost = new HeadlessGameHost();
        using var phase8RasterGame = new Phase8RasterizedFontSmokeGame(embeddedFonts);
        phase8RasterHost.RunFrames(phase8RasterGame, 3);

        if (!phase8RasterGame.Verified || phase8RasterHost.Renderer.LastFrameQuadCount < 1)
            throw new InvalidOperationException("Phase 8 TextureAtlas and RasterizedFontAtlas check failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 8 TextureAtlas and RasterizedFontAtlas verified under NativeAOT.");

        using var phase8FontCacheHost = new HeadlessGameHost();
        using var phase8FontCacheGame = new Phase8FontCacheSmokeGame(embeddedFonts);
        phase8FontCacheHost.RunFrames(phase8FontCacheGame, 5);

        if (!phase8FontCacheGame.Verified || phase8FontCacheHost.Renderer.LastFrameQuadCount < 2)
            throw new InvalidOperationException("Phase 8 FontCache, built-in Inter family, and Game.Fonts DI check failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 8 FontCache, built-in Inter, and Game.Fonts DI verified under NativeAOT.");

        using var phase8SpriteTextHost = new HeadlessGameHost();
        using var phase8SpriteTextGame = new Phase8SpriteTextSmokeGame(embeddedFonts);
        phase8SpriteTextHost.RunFrames(phase8SpriteTextGame, 5);

        if (!phase8SpriteTextGame.Verified
            || phase8SpriteTextHost.Renderer.LastFrameDrawCallCount < 2
            || phase8SpriteTextHost.Renderer.LastFrameQuadCount < 14)
        {
            throw new InvalidOperationException("Phase 8 TextBuilder and SpriteText (MSDF + Rasterized) check failed under NativeAOT.");
        }

        Console.WriteLine("kajarlabs.Framework Phase 8 TextBuilder and SpriteText (MSDF + Rasterized) verified under NativeAOT.");
    }
}

internal sealed class Phase8MsdfSmokeGame : Game
{
    private readonly IResourceProvider msdfResources;
    private MsdfFontAtlas? atlas;
    private ResolvedGlyph glyphA;
    private int draws;

    public Phase8MsdfSmokeGame(IResourceProvider msdfResources)
    {
        this.msdfResources = msdfResources;
    }

    public bool Verified { get; private set; }

    protected override void Load()
    {
        atlas = MsdfFontAtlas.TryLoad(Renderer, msdfResources, "smoke-msdf");

        if (atlas is null
            || atlas.Kind != GlyphAtlasKind.Msdf
            || !atlas.TryGetGlyph(new Rune('A'), 32f, out glyphA)
            || glyphA.Texture is null
            || !atlas.TryGetGlyph(new Rune(' '), 32f, out var glyphSpace)
            || glyphSpace.Texture is not null
            || !atlas.TryGetGlyph(new Rune(0x1F600), 32f, out _)
            || !atlas.TryGetFallbackGlyph(32f, out _)
            || MathF.Abs(atlas.GetKerning(new Rune('A'), new Rune('V')) - (-0.05f)) > 0.0001f)
        {
            throw new InvalidOperationException("MsdfFontAtlas sync load or lookup check failed under NativeAOT.");
        }

        using var asyncAtlas = MsdfFontAtlas.TryLoadAsync(Renderer, msdfResources, "smoke-msdf").GetAwaiter().GetResult();

        if (asyncAtlas is null || asyncAtlas.GlyphCount != atlas.GlyphCount)
            throw new InvalidOperationException("MsdfFontAtlas async load check failed under NativeAOT.");

        Verified = true;
    }

    protected override void Update()
    {
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref draws) >= 2, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render Phase 8 MSDF smoke quad within timeout.");
    }

    protected override void Draw()
    {
        if (glyphA.Texture is not null)
        {
            var msdfParams = glyphA.MsdfParameters;
            Renderer.DrawMsdfQuad(
                glyphA.Texture,
                new RectangleF(10f, 10f, 32f, 32f),
                glyphA.Metrics.TextureCoords,
                Color4.WHITE,
                in msdfParams);
            Interlocked.Increment(ref draws);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            atlas?.Dispose();

        base.Dispose(disposing);
    }
}

internal sealed class Phase8RasterizedFontSmokeGame : Game
{
    private readonly IResourceProvider fontResources;
    private RasterizedFontAtlas? fontAtlas;
    private ResolvedGlyph glyphA;
    private int draws;

    public Phase8RasterizedFontSmokeGame(IResourceProvider fontResources)
    {
        this.fontResources = fontResources;
    }

    public bool Verified { get; private set; }

    protected override void Load()
    {
        using (var rawAtlas = new TextureAtlas(Renderer, pageWidth: 20, pageHeight: 20, padding: 1))
        {
            var pixelBlock = new byte[8 * 8 * 4];
            Array.Fill(pixelBlock, (byte)255);

            for (var i = 0; i < 5; i++)
            {
                if (!rawAtlas.TryAdd(8, 8, pixelBlock, out _))
                    throw new InvalidOperationException("TextureAtlas multi-page packing failed under NativeAOT.");
            }

            if (rawAtlas.PageCount != 2 || rawAtlas.RegionCount != 5)
                throw new InvalidOperationException("TextureAtlas page growth count check failed under NativeAOT.");
        }

        fontAtlas = RasterizedFontAtlas.TryLoad(Renderer, fontResources, "smoke-test", pageWidth: 64, pageHeight: 64, padding: 1);

        if (fontAtlas is null
            || fontAtlas.Kind != GlyphAtlasKind.Rasterized
            || !fontAtlas.TryGetGlyph(new Rune('A'), 24f, out glyphA)
            || glyphA.Texture is null
            || !fontAtlas.TryGetGlyph(new Rune(' '), 24f, out var glyphSpace)
            || glyphSpace.Texture is not null
            || !fontAtlas.TryGetGlyph(new Rune(0x1F600), 24f, out _)
            || !fontAtlas.TryGetFallbackGlyph(24f, out _)
            || fontAtlas.TryGetGlyph(new Rune('Z'), 24f, out _)
            || MathF.Abs(fontAtlas.GetKerning(new Rune('A'), new Rune('V')) - (-0.06f)) > 0.0001f)
        {
            throw new InvalidOperationException("RasterizedFontAtlas sync load or lookup check failed under NativeAOT.");
        }

        using var asyncAtlas = RasterizedFontAtlas.TryLoadAsync(Renderer, fontResources, "smoke-test").GetAwaiter().GetResult();

        if (asyncAtlas is null || !asyncAtlas.TryGetGlyph(new Rune('g'), 32f, out _))
            throw new InvalidOperationException("RasterizedFontAtlas async load check failed under NativeAOT.");

        Verified = true;
    }

    protected override void Update()
    {
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref draws) >= 2, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render Phase 8 rasterized glyph smoke quad within timeout.");
    }

    protected override void Draw()
    {
        if (glyphA.Texture is not null)
        {
            Renderer.DrawQuad(
                glyphA.Texture,
                new RectangleF(10f, 10f, 24f, 24f),
                glyphA.Metrics.TextureCoords,
                Color4.WHITE);
            Interlocked.Increment(ref draws);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            fontAtlas?.Dispose();

        base.Dispose(disposing);
    }
}

internal sealed partial class Phase8FontCacheSmokeGame : Game
{
    private readonly Phase8FontDiDrawable child = new();
    private ResolvedGlyph interGlyph;
    private ResolvedGlyph fallbackEmojiGlyph;
    private int draws;

    public Phase8FontCacheSmokeGame(IResourceProvider extraFonts)
    {
        Resources.AddProvider(extraFonts, leaveOpen: true);
    }

    [Resolved]
    private FontCache resolvedFonts { get; set; } = null!;

    [Resolved]
    private IFontStore resolvedStore { get; set; } = null!;

    public bool Verified { get; private set; }

    protected override void Load()
    {
        if (!ReferenceEquals(Fonts, resolvedFonts)
            || !ReferenceEquals(Fonts, resolvedStore)
            || Fonts.LoadedAtlasCount != 0)
        {
            throw new InvalidOperationException("Game.Fonts DI or lazy initialization check failed under NativeAOT.");
        }

        // Load custom TrueType font and wire it into the fallback chain behind built-in Inter.
        _ = Fonts.LoadTrueType("SmokeEmoji", "smoke-test", pageWidth: 64, pageHeight: 64)
            ?? throw new InvalidOperationException("FontCache.LoadTrueType failed under NativeAOT.");

        Fonts.AddFallback("SmokeEmoji");

        // Verify built-in Inter lazy materialization (Regular + Bold Italic + "Default" alias) and fallback chain.
        var interRegular = Fonts.GetAtlas(FontUsage.DEFAULT);
        var interAlias = Fonts.GetAtlas(new FontUsage("Default", 20f));
        var interBoldItalic = Fonts.GetAtlas(new FontUsage("Inter", 24f, "Bold", italic: true));

        if (interRegular is null
            || !ReferenceEquals(interRegular, interAlias)
            || interBoldItalic is null
            || ReferenceEquals(interRegular, interBoldItalic)
            || !Fonts.TryGetGlyph(FontUsage.DEFAULT, new Rune('A'), out interGlyph)
            || interGlyph.Texture is null
            || !Fonts.TryGetGlyph(FontUsage.DEFAULT, new Rune(0x1F600), out fallbackEmojiGlyph)
            || fallbackEmojiGlyph.Texture is null
            || fallbackEmojiGlyph.Kind != GlyphAtlasKind.Rasterized)
        {
            throw new InvalidOperationException("FontCache built-in Inter or fallback chain check failed under NativeAOT.");
        }

        // Caller Dispose on cached atlas and resolved glyph texture must be safe no-ops.
        interRegular.Dispose();
        interGlyph.Texture.Dispose();

        Root.Add(child);

        if (!ReferenceEquals(Fonts, child.ResolvedStore) || !child.Verified)
            throw new InvalidOperationException("Drawable [Resolved] IFontStore injection failed under NativeAOT.");

        Verified = true;
    }

    protected override void Update()
    {
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref draws) >= 2, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render Phase 8 FontCache smoke quads within timeout.");
    }

    protected override void Draw()
    {
        if (interGlyph.Texture is not null && fallbackEmojiGlyph.Texture is not null)
        {
            var msdfParams = interGlyph.MsdfParameters;
            Renderer.DrawMsdfQuad(
                interGlyph.Texture,
                new RectangleF(10f, 10f, 24f, 24f),
                interGlyph.Metrics.TextureCoords,
                Color4.WHITE,
                in msdfParams);
            Renderer.DrawQuad(
                fallbackEmojiGlyph.Texture,
                new RectangleF(40f, 10f, 24f, 24f),
                fallbackEmojiGlyph.Metrics.TextureCoords,
                Color4.WHITE);
            Interlocked.Increment(ref draws);
        }
    }
}

internal sealed partial class Phase8FontDiDrawable : Drawable
{
    [Resolved]
    public IFontStore ResolvedStore { get; private set; } = null!;

    public bool Verified { get; private set; }

    protected override void Load()
        => Verified = ResolvedStore.TryGetGlyph(new FontUsage("Inter", 18f, "SemiBold"), new Rune('é'), out var g)
            && g.Texture is not null;
}

internal sealed class Phase8SpriteTextSmokeGame : Game
{
    private int updates;

    public Phase8SpriteTextSmokeGame(IResourceProvider extraFonts)
    {
        Resources.AddProvider(extraFonts, leaveOpen: true);
    }

    public bool Verified { get; private set; }

    protected override void Load()
    {
        _ = Fonts.LoadTrueType("SmokeRaster", "smoke-test", pageWidth: 128, pageHeight: 128)
            ?? throw new InvalidOperationException("FontCache.LoadTrueType failed in Phase8SpriteTextSmokeGame under NativeAOT.");

        var builder = new TextBuilder(Fonts)
        {
            Font = FontUsage.DEFAULT.With(size: 20f),
            AllowMultiline = true,
            MaxWidth = 90f,
            Alignment = TextAlignment.Centre,
        };
        builder.Build("Hello NativeAOT World");

        var truncatingBuilder = new TextBuilder(Fonts)
        {
            Font = FontUsage.DEFAULT.With(size: 20f),
            Truncate = true,
            MaxWidth = 60f,
        };
        truncatingBuilder.Build("Long Truncated Text");

        var fixedBuilder = new TextBuilder(Fonts)
        {
            Font = FontUsage.DEFAULT.With(size: 16f, fixedWidth: true),
            UseFullGlyphHeight = false,
        };
        fixedBuilder.Build("0123456789");

        var msdfLabel = new SpriteText
        {
            Text = "AOT SpriteText",
            Font = FontUsage.DEFAULT.With(size: 24f),
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };
        msdfLabel.FadeTo(0.8f, 100.0)
                 .ScaleTo(new Vector2(1.1f, 1.1f), 100.0)
                 .RotateTo(5f, 100.0);

        var wrapper = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            AutoSizeAxes = Axes.Both,
            Padding = MarginPadding.All(8f),
        };
        wrapper.Add(msdfLabel);

        var maskedRasterHost = new Container
        {
            Position = new Vector2(10f, 10f),
            Size = new Vector2(200f, 48f),
            Masking = true,
        };

        var rasterLabel = new SpriteText
        {
            Text = "AVgg",
            Font = new FontUsage("SmokeRaster", 22f),
            Width = 180f,
            TextAlignment = TextAlignment.Right,
        };
        maskedRasterHost.Add(rasterLabel);

        Root.AddRange([wrapper, maskedRasterHost]);

        if (builder.LineCount < 2
            || builder.Glyphs.Length == 0
            || !truncatingBuilder.IsTruncated
            || truncatingBuilder.Bounds.X > 60f
            || fixedBuilder.Glyphs.Length != 10
            || fixedBuilder.Bounds.Y <= 0f
            || msdfLabel.DrawSize != msdfLabel.TextBounds
            || msdfLabel.DrawSize.X <= 0f
            || wrapper.DrawSize != msdfLabel.DrawSize + new Vector2(16f, 16f)
            || rasterLabel.TextBounds.X <= 0f)
        {
            throw new InvalidOperationException("Phase 8 TextBuilder or SpriteText (MSDF + Rasterized) layout/auto-size check failed under NativeAOT.");
        }

        Verified = true;
    }

    protected override void Update()
    {
        base.Update();

        if (++updates >= 2 && !SpinWait.SpinUntil(() => Renderer.LastFrameQuadCount > 0, TimeSpan.FromSeconds(5)))
            throw new TimeoutException("DrawThread did not render Phase 8 SpriteText smoke quads within timeout.");
    }
}
