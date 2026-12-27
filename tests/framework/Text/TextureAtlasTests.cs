using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using kajarlabs.Framework.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Text;

public sealed class TextureAtlasTests
{
    private const float float_tolerance = 1e-6f;

    [Fact]
    public void PacksMultipleRegionsWithOnePixelTransparentGutterAndExactUvs()
    {
        var renderer = new RecordingAtlasRenderer();
        using var atlas = new TextureAtlas(renderer, pageWidth: 32, pageHeight: 32, padding: 1);

        Assert.Equal(32, atlas.PageWidth);
        Assert.Equal(32, atlas.PageHeight);
        Assert.Equal(1, atlas.Padding);
        Assert.Equal(30, atlas.MaxRegionWidth);
        Assert.Equal(30, atlas.MaxRegionHeight);
        Assert.Equal(0, atlas.PageCount);
        Assert.Equal(0, atlas.RegionCount);

        var redPixels = createSolidRgba(6, 4, 220, 40, 20, 255);
        var greenPixels = createSolidRgba(10, 8, 30, 200, 60, 255);
        var bluePixels = createSolidRgba(8, 12, 40, 80, 240, 255);

        Assert.True(atlas.TryAdd(6, 4, redPixels, out var red));
        Assert.True(atlas.TryAdd(10, 8, greenPixels, out var green));
        Assert.True(atlas.TryAdd(8, 12, bluePixels, out var blue));

        Assert.Equal(1, atlas.PageCount);
        Assert.Equal(3, atlas.RegionCount);
        Assert.Same(atlas.GetPage(0), red.Texture);
        Assert.Same(atlas.GetPage(0), green.Texture);
        Assert.Same(atlas.GetPage(0), blue.Texture);

        // Verify normalized UV rectangles match inner Bounds (excluding 1px gutter).
        assertExactUvs(red, 32, 32);
        assertExactUvs(green, 32, 32);
        assertExactUvs(blue, 32, 32);

        // Verify padded slots never overlap on the page.
        var redPadded = expand(red.Bounds, 1);
        var greenPadded = expand(green.Bounds, 1);
        var bluePadded = expand(blue.Bounds, 1);
        Assert.False(redPadded.Intersects(greenPadded));
        Assert.False(redPadded.Intersects(bluePadded));
        Assert.False(greenPadded.Intersects(bluePadded));

        // Verify uploaded pixel contents and 1px transparent gutter on all four sides of every region.
        var page = renderer.CreatedTextures[0];
        Assert.Equal(3, page.Uploads.Count);
        assertRegionPixelsAndTransparentGutter(page, red.Bounds, padding: 1, 220, 40, 20, 255);
        assertRegionPixelsAndTransparentGutter(page, green.Bounds, padding: 1, 30, 200, 60, 255);
        assertRegionPixelsAndTransparentGutter(page, blue.Bounds, padding: 1, 40, 80, 240, 255);
    }

    [Fact]
    public void GrowsAcrossMultiplePagesWhenCurrentPageFillsUp()
    {
        var renderer = new RecordingAtlasRenderer();

        // 20x20 page with 1px padding: each 8x8 region takes 10x10 -> exactly 4 regions per page.
        using var atlas = new TextureAtlas(renderer, pageWidth: 20, pageHeight: 20, padding: 1);

        var regions = new List<TextureAtlasRegion>();
        var pixels = createSolidRgba(8, 8, 255, 255, 255, 255);

        for (var i = 0; i < 9; i++)
        {
            Assert.True(atlas.TryAdd(8, 8, pixels, out var region));
            regions.Add(region);
        }

        Assert.Equal(3, atlas.PageCount);
        Assert.Equal(9, atlas.RegionCount);
        Assert.Equal(3, renderer.CreatedTextures.Count);

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(0, regions[i].PageIndex);
            Assert.Same(atlas.GetPage(0), regions[i].Texture);
        }

        for (var i = 4; i < 8; i++)
        {
            Assert.Equal(1, regions[i].PageIndex);
            Assert.Same(atlas.GetPage(1), regions[i].Texture);
        }

        Assert.Equal(2, regions[8].PageIndex);
        Assert.Same(atlas.GetPage(2), regions[8].Texture);

        // Verify no padded regions overlap on any page.
        for (var pageIndex = 0; pageIndex < atlas.PageCount; pageIndex++)
        {
            var pageRegions = regions.Where(r => r.PageIndex == pageIndex).ToList();

            for (var i = 0; i < pageRegions.Count; i++)
            {
                var paddedA = expand(pageRegions[i].Bounds, 1);

                for (var j = i + 1; j < pageRegions.Count; j++)
                    Assert.False(paddedA.Intersects(expand(pageRegions[j].Bounds, 1)));
            }
        }
    }

    [Fact]
    public void SupportsZeroPaddingWithoutExtraStagingPadding()
    {
        var renderer = new RecordingAtlasRenderer();
        using var atlas = new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: 0);

        var pixels = createSolidRgba(8, 8, 10, 20, 30, 40);

        for (var i = 0; i < 4; i++)
            Assert.True(atlas.TryAdd(8, 8, pixels, out _));

        Assert.Equal(1, atlas.PageCount);
        Assert.Equal(4, atlas.RegionCount);
        Assert.Equal(new RectangleI(0, 0, 8, 8), renderer.CreatedTextures[0].Uploads[0]);
    }

    [Fact]
    public void TryAddAlphaMaskExpandsCoverageToWhiteRgba8WithTransparentGutter()
    {
        var renderer = new RecordingAtlasRenderer();
        using var atlas = new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: 1);

        byte[] coverage = [0, 64, 128, 255];
        Assert.True(atlas.TryAddAlphaMask(2, 2, coverage, out var region));
        Assert.Equal(new RectangleI(1, 1, 2, 2), region.Bounds);

        var page = renderer.CreatedTextures[0];
        Assert.Equal((255, 255, 255, 0), page.GetPixel(1, 1));
        Assert.Equal((255, 255, 255, 64), page.GetPixel(2, 1));
        Assert.Equal((255, 255, 255, 128), page.GetPixel(1, 2));
        Assert.Equal((255, 255, 255, 255), page.GetPixel(2, 2));

        // 1px transparent gutter around (1, 1, 2, 2) -> box (0, 0, 4, 4).
        for (var x = 0; x < 4; x++)
        {
            Assert.Equal((0, 0, 0, 0), page.GetPixel(x, 0));
            Assert.Equal((0, 0, 0, 0), page.GetPixel(x, 3));
        }

        for (var y = 0; y < 4; y++)
        {
            Assert.Equal((0, 0, 0, 0), page.GetPixel(0, y));
            Assert.Equal((0, 0, 0, 0), page.GetPixel(3, y));
        }
    }

    [Fact]
    public void RejectsOversizedRegionsAndRespectsMaxPagesCleanly()
    {
        using var renderer = new NullRenderer(64, 64);
        using var atlas = new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: 1, maxPages: 1);

        // MaxRegionWidth / MaxRegionHeight is 14 -> 15x4 does not fit and must not allocate a page.
        Assert.False(atlas.TryAdd(15, 4, new byte[15 * 4 * 4], out var oversized));
        Assert.Equal(default, oversized);
        Assert.Equal(0, atlas.PageCount);

        // 14x14 fills the single allowed page completely.
        Assert.True(atlas.TryAdd(14, 14, new byte[14 * 14 * 4], out var full));
        Assert.Equal(1, atlas.PageCount);
        Assert.Equal(new RectangleI(1, 1, 14, 14), full.Bounds);

        // Next region cannot fit and maxPages == 1 prevents allocating a second page.
        Assert.False(atlas.TryAdd(1, 1, new byte[4], out var rejected));
        Assert.Equal(default, rejected);
        Assert.Equal(1, atlas.PageCount);
        Assert.Equal(1, atlas.RegionCount);
    }

    [Fact]
    public void ValidatesConstructorArgumentsAndAddArguments()
    {
        using var renderer = new NullRenderer(64, 64);

        Assert.Throws<ArgumentNullException>(() => new TextureAtlas(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 0, pageHeight: 16));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 16, pageHeight: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 2, pageHeight: 16, padding: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 16, pageHeight: 2, padding: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, maxPages: 0));

        using var atlas = new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryAdd(0, 4, [], out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.TryAdd(4, -2, [], out _));
        Assert.Throws<ArgumentException>(() => atlas.TryAdd(4, 4, new byte[8], out _));
        Assert.Throws<ArgumentException>(() => atlas.TryAddAlphaMask(4, 4, new byte[8], out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => atlas.GetPage(0));

        var texA = renderer.CreateTexture(8, 8);
        var texB = renderer.CreateTexture(8, 8);

        try
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TextureAtlasRegion(-1, texA, RectangleI.EMPTY, RectangleF.EMPTY));
            Assert.Throws<ArgumentNullException>(() => new TextureAtlasRegion(0, null!, RectangleI.EMPTY, RectangleF.EMPTY));

            var r1 = new TextureAtlasRegion(0, texA, new RectangleI(1, 1, 4, 4), new RectangleF(0.125f, 0.125f, 0.5f, 0.5f));
            var r2 = new TextureAtlasRegion(0, texA, new RectangleI(1, 1, 4, 4), new RectangleF(0.125f, 0.125f, 0.5f, 0.5f));
            var r3 = new TextureAtlasRegion(0, texB, new RectangleI(1, 1, 4, 4), new RectangleF(0.125f, 0.125f, 0.5f, 0.5f));

            Assert.True(r1 == r2);
            Assert.False(r1 != r2);
            Assert.True(r1.Equals((object)r2));
            Assert.Equal(r1.GetHashCode(), r2.GetHashCode());
            Assert.True(r1 != r3);
        }
        finally
        {
            texA.Dispose();
            texB.Dispose();
        }
    }

    [Fact]
    public void UploadFailureDoesNotLeakPageTextureOrCorruptSkyline()
    {
        var renderer = new SelectiveFailureRenderer();
        using var atlas = new TextureAtlas(renderer, pageWidth: 16, pageHeight: 16, padding: 1);

        // First upload fails on brand-new page -> texture must be disposed and not retained.
        renderer.FailNextUpload = true;
        Assert.Throws<InvalidOperationException>(() => atlas.TryAdd(6, 6, new byte[6 * 6 * 4], out _));
        Assert.Equal(1, renderer.CreatedCount);
        Assert.Equal(1, renderer.DisposedCount);
        Assert.Equal(0, atlas.PageCount);
        Assert.Equal(0, atlas.RegionCount);

        // Retry succeeds on a fresh page.
        Assert.True(atlas.TryAdd(6, 6, new byte[6 * 6 * 4], out var first));
        Assert.Equal(new RectangleI(1, 1, 6, 6), first.Bounds);
        Assert.Equal(1, atlas.PageCount);

        // Fail an upload on the existing page -> skyline must remain uncorrupted so next add gets the exact same spot.
        renderer.FailNextUpload = true;
        Assert.Throws<InvalidOperationException>(() => atlas.TryAdd(6, 6, new byte[6 * 6 * 4], out _));
        Assert.Equal(1, atlas.RegionCount);

        Assert.True(atlas.TryAdd(6, 6, new byte[6 * 6 * 4], out var second));
        Assert.Equal(new RectangleI(9, 1, 6, 6), second.Bounds);
        Assert.Equal(1, atlas.PageCount);
        Assert.Equal(2, atlas.RegionCount);
    }

    [Fact]
    public void DisposesAllOwnedGpuPagesDeterministicallyAndRejectsPostDisposeAccess()
    {
        var fakeWindow = new nint(0x4300);
        var backend = new TrackingGpuBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(fakeWindow);

        var atlas = new TextureAtlas(gpuRenderer, pageWidth: 16, pageHeight: 16, padding: 1);
        var block = new byte[14 * 14 * 4];

        Assert.True(atlas.TryAdd(14, 14, block, out _));
        Assert.True(atlas.TryAdd(14, 14, block, out _));
        Assert.Equal(2, atlas.PageCount);
        Assert.Equal(3, gpuRenderer.TextureManager!.LiveTextureCount); // WhitePixel + 2 atlas pages.

        atlas.Dispose();
        Assert.Equal(0, atlas.PageCount);
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        // Idempotent second Dispose().
        atlas.Dispose();
        Assert.Equal(1, gpuRenderer.TextureManager.LiveTextureCount);

        // Frame 1 attaches deferred disposals to a fence; frame 2 collects completed fence.
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        gpuRenderer.BeginFrame();
        gpuRenderer.EndFrame();
        Assert.Equal(2, backend.ReleasedTextureCount);

        Assert.Throws<ObjectDisposedException>(() => atlas.GetPage(0));
        Assert.Throws<ObjectDisposedException>(() => atlas.TryAdd(2, 2, new byte[16], out _));
        Assert.Throws<ObjectDisposedException>(() => atlas.TryAddAlphaMask(2, 2, new byte[4], out _));
    }

    private static byte[] createSolidRgba(int width, int height, byte r, byte g, byte b, byte a)
    {
        var data = new byte[width * height * 4];

        for (var i = 0; i < data.Length; i += 4)
        {
            data[i] = r;
            data[i + 1] = g;
            data[i + 2] = b;
            data[i + 3] = a;
        }

        return data;
    }

    private static RectangleI expand(RectangleI rect, int padding)
        => new(rect.X - padding, rect.Y - padding, rect.Width + (padding * 2), rect.Height + (padding * 2));

    private static void assertExactUvs(in TextureAtlasRegion region, int pageWidth, int pageHeight)
    {
        Assert.Equal((float)region.Bounds.X / pageWidth, region.TextureCoords.X, float_tolerance);
        Assert.Equal((float)region.Bounds.Y / pageHeight, region.TextureCoords.Y, float_tolerance);
        Assert.Equal((float)region.Bounds.Width / pageWidth, region.TextureCoords.Width, float_tolerance);
        Assert.Equal((float)region.Bounds.Height / pageHeight, region.TextureCoords.Height, float_tolerance);
    }

    private static void assertRegionPixelsAndTransparentGutter(
        RecordingTexture page,
        RectangleI bounds,
        int padding,
        byte r,
        byte g,
        byte b,
        byte a)
    {
        for (var y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (var x = bounds.Left; x < bounds.Right; x++)
                Assert.Equal((r, g, b, a), page.GetPixel(x, y));
        }

        var padded = expand(bounds, padding);

        for (var x = padded.Left; x < padded.Right; x++)
        {
            Assert.Equal((0, 0, 0, 0), page.GetPixel(x, padded.Top));
            Assert.Equal((0, 0, 0, 0), page.GetPixel(x, padded.Bottom - 1));
        }

        for (var y = padded.Top; y < padded.Bottom; y++)
        {
            Assert.Equal((0, 0, 0, 0), page.GetPixel(padded.Left, y));
            Assert.Equal((0, 0, 0, 0), page.GetPixel(padded.Right - 1, y));
        }
    }

    private sealed class TrackingGpuBackend : StubGpuBackend
    {
        public int ReleasedTextureCount { get; private set; }

        public override void ReleaseTexture(nint device, nint texture) => ReleasedTextureCount++;
    }

    private sealed class RecordingAtlasRenderer : IRenderer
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
            // Pre-fill with sentinel non-zero bytes to prove that transparent gutters are explicitly uploaded.
            Array.Fill(pixels, (byte)0xCC);
        }

        public int Width { get; }

        public int Height { get; }

        public bool IsDisposed { get; private set; }

        public List<RectangleI> Uploads { get; } = [];

        public (byte R, byte G, byte B, byte A) GetPixel(int x, int y)
        {
            var offset = ((y * Width) + x) * 4;
            return (pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3]);
        }

        public void SetData(ReadOnlySpan<byte> rgba8Pixels)
            => SetData(new RectangleI(0, 0, Width, Height), rgba8Pixels);

        public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            TextureValidation.ValidateUpload(Width, Height, region, rgba8Pixels.Length);

            Uploads.Add(region);

            var srcRowBytes = region.Width * 4;

            for (var y = 0; y < region.Height; y++)
            {
                var dstOffset = (((region.Y + y) * Width) + region.X) * 4;
                rgba8Pixels.Slice(y * srcRowBytes, srcRowBytes).CopyTo(pixels.AsSpan(dstOffset, srcRowBytes));
            }
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class SelectiveFailureRenderer : IRenderer
    {
        public bool FailNextUpload { get; set; }

        public int CreatedCount { get; private set; }

        public int DisposedCount { get; private set; }

        public Viewport Viewport => new(new RectangleI(0, 0, 100, 100));

        public ITexture WhitePixel => throw new NotSupportedException();

        public int LastFrameDrawCallCount => 0;

        public int LastFrameQuadCount => 0;

        public ITexture CreateTexture(int width, int height)
        {
            CreatedCount++;
            return new SelectiveFailureTexture(this, width, height);
        }

        public void RecordDispose() => DisposedCount++;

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

        private sealed class SelectiveFailureTexture : ITexture
        {
            private readonly SelectiveFailureRenderer owner;

            public SelectiveFailureTexture(SelectiveFailureRenderer owner, int width, int height)
            {
                this.owner = owner;
                Width = width;
                Height = height;
            }

            public int Width { get; }

            public int Height { get; }

            public void SetData(ReadOnlySpan<byte> rgba8Pixels)
                => SetData(new RectangleI(0, 0, Width, Height), rgba8Pixels);

            public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
            {
                TextureValidation.ValidateUpload(Width, Height, region, rgba8Pixels.Length);

                if (owner.FailNextUpload)
                {
                    owner.FailNextUpload = false;
                    throw new InvalidOperationException("Simulated incremental upload failure.");
                }
            }

            public void Dispose() => owner.RecordDispose();
        }
    }
}
