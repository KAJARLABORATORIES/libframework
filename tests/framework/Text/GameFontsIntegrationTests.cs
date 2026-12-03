using System.Text;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.IO;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Tests.Text;

[Collection("SDL")]
public sealed partial class GameFontsIntegrationTests : IDisposable
{
    private const string text_fixtures_prefix = "kajarlabs.Framework.Tests.Text.Fixtures";
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), "kajarlabs-gamefonts-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
            Directory.Delete(tempDir, recursive: true);
    }

    [Fact]
    public void AccessingGameFontsBeforeHostLoadThrowsInvalidOperationException()
    {
        using var game = new Game();
        Assert.Throws<InvalidOperationException>(() => _ = game.Fonts);
    }

    [Fact]
    public void GameFontsProbesFontsNamespaceResolvesDiAndRendersBuiltInAndCustomAtlases()
    {
        var storage = new FileSystemStorage(tempDir);
        writeFixture(storage, "Fonts/custom-disk.ttf", "compact-test.ttf");
        writeFixture(storage, "root-msdf.json", "compact-msdf.json");
        writeFixture(storage, "root-msdf.png", "compact-msdf.png");

        using var host = new HeadlessGameHost();
        using var game = new FontDiSmokeGame(storage);

        host.RunFrames(game, 500);

        Assert.Same(game.Fonts, game.ResolvedFontCache);
        Assert.Same(game.Fonts, game.ResolvedFontStore);
        Assert.Same(game.Fonts, game.SyncChild.ResolvedFontCache);
        Assert.Same(game.Fonts, game.SyncChild.ResolvedFontStore);
        Assert.Equal(LoadState.Loaded, game.AsyncChild.LoadState);
        Assert.Same(game.Fonts, game.AsyncChild.ResolvedFontStore);
        Assert.True(game.AsyncChild.LoadedCustomFont);

        Assert.NotNull(game.BuiltInInterRegular);
        Assert.NotNull(game.BuiltInInterBoldItalic);
        Assert.NotNull(game.FontsScopedTtf);
        Assert.NotNull(game.RootFallbackMsdf);
        Assert.True(host.Renderer.LastFrameQuadCount >= 2);
    }

    [Fact]
    public void GameDisposeReleasesFontsSafelyBeforeOrAfterHostDispose()
    {
        using var host = new HeadlessGameHost();
        var game = new BuiltInInterGame();
        host.RunFrames(game, 3);

        Assert.True(game.Fonts.LoadedAtlasCount >= 1);

        // Dispose game explicitly while host is still alive; host disposal afterward must also remain safe.
        game.Dispose();
        Assert.Throws<ObjectDisposedException>(() => game.Fonts.GetAtlas(FontUsage.DEFAULT));
    }

    private static void writeFixture(Storage storage, string relativePath, string fixtureName)
    {
        using var embedded = new AssemblyResourceProvider(typeof(GameFontsIntegrationTests).Assembly, text_fixtures_prefix);
        var bytes = embedded.GetBytes(fixtureName)
            ?? throw new InvalidOperationException($"Missing embedded test fixture '{fixtureName}'.");

        using var output = storage.GetStream(relativePath, FileAccess.Write, FileMode.Create);
        output.Write(bytes, 0, bytes.Length);
    }

    private sealed partial class BuiltInInterGame : Game
    {
        protected override void Load()
            => _ = Fonts.GetAtlas(FontUsage.DEFAULT);
    }

    private sealed partial class FontDiSmokeGame : Game
    {
        private ResolvedGlyph interGlyph;
        private ResolvedGlyph ttfGlyph;
        private Task? asyncLoadTask;
        private int draws;

        public FontDiSmokeGame(Storage diskStorage)
        {
            Resources.AddProvider(new StorageResourceProvider(diskStorage), leaveOpen: false);
        }

        [Resolved]
        public FontCache ResolvedFontCache { get; private set; } = null!;

        [Resolved]
        public IFontStore ResolvedFontStore { get; private set; } = null!;

        public SyncFontDrawable SyncChild { get; } = new();

        public AsyncFontDrawable AsyncChild { get; } = new();

        public IFontAtlas? BuiltInInterRegular { get; private set; }

        public IFontAtlas? BuiltInInterBoldItalic { get; private set; }

        public IFontAtlas? FontsScopedTtf { get; private set; }

        public IFontAtlas? RootFallbackMsdf { get; private set; }

        protected override void Load()
        {
            BuiltInInterRegular = Fonts.GetAtlas(FontUsage.DEFAULT);
            BuiltInInterBoldItalic = Fonts.GetAtlas(new FontUsage("Inter", 24f, "Bold", italic: true));

            // Probed inside Fonts/ namespace first.
            FontsScopedTtf = Fonts.LoadTrueType("DiskTtf", "custom-disk");

            // Falls back to root of Game.Resources when not found in Fonts/.
            RootFallbackMsdf = Fonts.LoadMsdf("RootMsdf", "root-msdf");

            Assert.True(Fonts.TryGetGlyph(FontUsage.DEFAULT, new Rune('A'), out interGlyph));
            Assert.True(Fonts.TryGetGlyph(new FontUsage("DiskTtf", 24f), new Rune('A'), out ttfGlyph));

            Root.Add(SyncChild);
            asyncLoadTask = Root.LoadComponentAsync(AsyncChild, loaded => Root.Add(loaded));
        }

        protected override void Update()
        {
            if (asyncLoadTask is { IsCompleted: true } && AsyncChild.LoadState == LoadState.Loaded)
            {
                if (Volatile.Read(ref draws) < 1)
                    SpinWait.SpinUntil(() => Volatile.Read(ref draws) >= 1, TimeSpan.FromSeconds(5));

                Exit();
                return;
            }

            Thread.Sleep(1);
        }

        protected override void Draw()
        {
            if (interGlyph.Texture is not null)
            {
                var msdfParams = interGlyph.MsdfParameters;
                Renderer.DrawMsdfQuad(
                    interGlyph.Texture,
                    new RectangleF(10f, 10f, 24f, 24f),
                    interGlyph.Metrics.TextureCoords,
                    Color4.WHITE,
                    in msdfParams);
            }

            if (ttfGlyph.Texture is not null)
            {
                Renderer.DrawQuad(
                    ttfGlyph.Texture,
                    new RectangleF(40f, 10f, 24f, 24f),
                    ttfGlyph.Metrics.TextureCoords,
                    Color4.WHITE);
            }

            Interlocked.Increment(ref draws);
        }
    }

    private sealed partial class SyncFontDrawable : Drawable
    {
        [Resolved]
        public FontCache ResolvedFontCache { get; private set; } = null!;

        [Resolved]
        public IFontStore ResolvedFontStore { get; private set; } = null!;
    }

    private sealed partial class AsyncFontDrawable : Drawable
    {
        [Resolved]
        public IFontStore ResolvedFontStore { get; private set; } = null!;

        public bool LoadedCustomFont { get; private set; }

        protected override void Load()
            => LoadedCustomFont = ResolvedFontStore.TryGetGlyph(new FontUsage("RootMsdf", 20f), new Rune('A'), out _);
    }
}
