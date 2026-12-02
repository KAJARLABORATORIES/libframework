using System.Buffers;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Dynamically packs rectangular RGBA8 sub-regions into one or more GPU-backed <see cref="ITexture"/> pages using
/// skyline bottom-left bin packing, optional transparent gutter padding to prevent bilinear filtering bleed, and
/// incremental sub-region uploads via <see cref="ITexture.SetData(RectangleI, ReadOnlySpan{byte})"/>.
/// </summary>
public sealed class TextureAtlas : IDisposable
{
    /// <summary>
    /// The default width and height in pixels for newly allocated atlas pages.
    /// </summary>
    public const int DEFAULT_PAGE_SIZE = 512;

    /// <summary>
    /// The default transparent gutter padding in pixels added around every side of each packed region.
    /// </summary>
    public const int DEFAULT_PADDING = 1;

    private readonly IRenderer renderer;
    private readonly Lock atlasLock = new();
    private readonly List<SkylinePage> pages = [];
    private int regionCount;
    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextureAtlas"/> class.
    /// </summary>
    /// <param name="renderer">The renderer used to allocate and upload GPU atlas page textures.</param>
    /// <param name="pageWidth">Width of each atlas page texture in pixels. Must be greater than <c>2 * padding</c>.</param>
    /// <param name="pageHeight">Height of each atlas page texture in pixels. Must be greater than <c>2 * padding</c>.</param>
    /// <param name="padding">
    /// Number of transparent gutter pixels uploaded around all four sides of each packed region. Defaults to <c>1</c>.
    /// </param>
    /// <param name="maxPages">Maximum number of atlas pages that may be allocated. Must be positive.</param>
    public TextureAtlas(
        IRenderer renderer,
        int pageWidth = DEFAULT_PAGE_SIZE,
        int pageHeight = DEFAULT_PAGE_SIZE,
        int padding = DEFAULT_PADDING,
        int maxPages = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        TextureValidation.ValidateDimensions(pageWidth, pageHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxPages, 0);

        var maxPageBytes = (long)pageWidth * pageHeight * TextureValidation.BYTES_PER_PIXEL;

        if (maxPageBytes > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageWidth),
                $"Atlas page dimensions ({pageWidth}x{pageHeight}) exceed maximum RGBA8 buffer capacity.");
        }

        var doublePadding = (long)padding * 2;

        if (pageWidth <= doublePadding)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageWidth),
                pageWidth,
                $"Page width ({pageWidth}) must be greater than twice the padding ({doublePadding}).");
        }

        if (pageHeight <= doublePadding)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageHeight),
                pageHeight,
                $"Page height ({pageHeight}) must be greater than twice the padding ({doublePadding}).");
        }

        this.renderer = renderer;
        PageWidth = pageWidth;
        PageHeight = pageHeight;
        Padding = padding;
        MaxPages = maxPages;
        MaxRegionWidth = pageWidth - (padding * 2);
        MaxRegionHeight = pageHeight - (padding * 2);
    }

    /// <summary>
    /// Gets the width of each atlas page texture in pixels.
    /// </summary>
    public int PageWidth { get; }

    /// <summary>
    /// Gets the height of each atlas page texture in pixels.
    /// </summary>
    public int PageHeight { get; }

    /// <summary>
    /// Gets the transparent gutter padding in pixels added around all four sides of each packed region.
    /// </summary>
    public int Padding { get; }

    /// <summary>
    /// Gets the maximum number of atlas pages that this atlas may allocate.
    /// </summary>
    public int MaxPages { get; }

    /// <summary>
    /// Gets the maximum packable region width in pixels (<c>PageWidth - 2 * Padding</c>).
    /// </summary>
    public int MaxRegionWidth { get; }

    /// <summary>
    /// Gets the maximum packable region height in pixels (<c>PageHeight - 2 * Padding</c>).
    /// </summary>
    public int MaxRegionHeight { get; }

    /// <summary>
    /// Gets the number of GPU texture pages currently allocated by this atlas.
    /// </summary>
    public int PageCount
    {
        get
        {
            lock (atlasLock)
                return pages.Count;
        }
    }

    /// <summary>
    /// Gets the total number of sub-regions packed across all pages.
    /// </summary>
    public int RegionCount => Volatile.Read(ref regionCount);

    /// <summary>
    /// Gets the backing GPU texture for the specified zero-based <paramref name="pageIndex"/>.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The <see cref="ITexture"/> owned by this atlas for <paramref name="pageIndex"/>.</returns>
    /// <exception cref="ObjectDisposedException">This atlas has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is outside <c>[0, PageCount)</c>.</exception>
    public ITexture GetPage(int pageIndex)
    {
        lock (atlasLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, pages.Count);

            return pages[pageIndex].Texture;
        }
    }

    /// <summary>
    /// Attempts to pack and incrementally upload an RGBA8 sub-region of dimensions
    /// <paramref name="width"/>x<paramref name="height"/> into this atlas, allocating a new page if existing pages
    /// are full and <see cref="PageCount"/> is below <see cref="MaxPages"/>.
    /// </summary>
    /// <param name="width">Width of the region in pixels. Must be positive.</param>
    /// <param name="height">Height of the region in pixels. Must be positive.</param>
    /// <param name="rgba8Pixels">Tightly packed RGBA8 pixel data of length <c>width * height * 4</c>.</param>
    /// <param name="region">When this method returns <see langword="true"/>, describes the packed sub-region.</param>
    /// <returns>
    /// <see langword="true"/> if the region fit and was uploaded; <see langword="false"/> if the region exceeds
    /// <see cref="MaxRegionWidth"/>/<see cref="MaxRegionHeight"/> or the atlas has reached <see cref="MaxPages"/>.
    /// </returns>
    /// <exception cref="ObjectDisposedException">This atlas has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> is non-positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="rgba8Pixels"/> length does not match <c>width * height * 4</c>.</exception>
    public bool TryAdd(int width, int height, ReadOnlySpan<byte> rgba8Pixels, out TextureAtlasRegion region)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        TextureValidation.ValidateDimensions(width, height);

        var expectedBytes = checked((long)width * height * TextureValidation.BYTES_PER_PIXEL);

        if (rgba8Pixels.Length != expectedBytes)
        {
            throw new ArgumentException(
                $"Pixel buffer length {rgba8Pixels.Length} does not match expected RGBA8 byte count {expectedBytes} for region {width}x{height}.",
                nameof(rgba8Pixels));
        }

        return tryAddCore(width, height, rgba8Pixels, isAlphaMask: false, out region);
    }

    /// <summary>
    /// Attempts to pack and upload a 1-byte-per-pixel alpha coverage bitmap, expanding it in-place to straight RGBA8
    /// <c>(255, 255, 255, coverage)</c> with a transparent <see cref="Padding"/>-pixel gutter inside a pooled staging
    /// buffer.
    /// </summary>
    internal bool TryAddAlphaMask(int width, int height, ReadOnlySpan<byte> alphaCoverage, out TextureAtlasRegion region)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        TextureValidation.ValidateDimensions(width, height);

        var expectedBytes = checked((long)width * height);

        if (alphaCoverage.Length != expectedBytes)
        {
            throw new ArgumentException(
                $"Alpha coverage buffer length {alphaCoverage.Length} does not match expected byte count {expectedBytes} for region {width}x{height}.",
                nameof(alphaCoverage));
        }

        return tryAddCore(width, height, alphaCoverage, isAlphaMask: true, out region);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ITexture[]? texturesToDispose;

        lock (atlasLock)
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            if (pages.Count > 0)
            {
                texturesToDispose = new ITexture[pages.Count];

                for (var i = 0; i < pages.Count; i++)
                    texturesToDispose[i] = pages[i].Texture;

                pages.Clear();
            }
            else
            {
                texturesToDispose = null;
            }
        }

        if (texturesToDispose is null)
            return;

        for (var i = 0; i < texturesToDispose.Length; i++)
            texturesToDispose[i].Dispose();
    }

    private bool tryAddCore(
        int width,
        int height,
        ReadOnlySpan<byte> sourcePixels,
        bool isAlphaMask,
        out TextureAtlasRegion region)
    {
        if (width > MaxRegionWidth || height > MaxRegionHeight)
        {
            region = default;
            return false;
        }

        var slotWidth = width + (Padding * 2);
        var slotHeight = height + (Padding * 2);

        lock (atlasLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var targetPageIndex = -1;
            var bestNodeIndex = -1;
            var bestX = 0;
            var bestY = 0;

            for (var i = 0; i < pages.Count; i++)
            {
                if (pages[i].TryFindPlacement(slotWidth, slotHeight, out bestX, out bestY, out bestNodeIndex))
                {
                    targetPageIndex = i;
                    break;
                }
            }

            SkylinePage targetPage;
            var createdNewPage = false;

            if (targetPageIndex >= 0)
            {
                targetPage = pages[targetPageIndex];
            }
            else
            {
                if (pages.Count >= MaxPages)
                {
                    region = default;
                    return false;
                }

                var texture = renderer.CreateTexture(PageWidth, PageHeight);
                targetPage = new SkylinePage(texture, PageWidth, PageHeight);

                if (!targetPage.TryFindPlacement(slotWidth, slotHeight, out bestX, out bestY, out bestNodeIndex))
                {
                    texture.Dispose();
                    region = default;
                    return false;
                }

                targetPageIndex = pages.Count;
                createdNewPage = true;
            }

            var paddedRect = new RectangleI(bestX, bestY, slotWidth, slotHeight);

            try
            {
                if (isAlphaMask)
                    uploadAlphaMask(targetPage.Texture, paddedRect, width, height, sourcePixels);
                else
                    uploadRgba8(targetPage.Texture, paddedRect, width, height, sourcePixels);
            }
            catch
            {
                if (createdNewPage)
                    targetPage.Texture.Dispose();

                throw;
            }

            targetPage.CommitPlacement(bestNodeIndex, bestX, bestY, slotWidth, slotHeight);

            if (createdNewPage)
                pages.Add(targetPage);

            Interlocked.Increment(ref regionCount);

            var innerBounds = new RectangleI(bestX + Padding, bestY + Padding, width, height);
            var textureCoords = new RectangleF(
                (float)innerBounds.X / PageWidth,
                (float)innerBounds.Y / PageHeight,
                (float)innerBounds.Width / PageWidth,
                (float)innerBounds.Height / PageHeight);

            region = new TextureAtlasRegion(targetPageIndex, targetPage.Texture, innerBounds, textureCoords);
            return true;
        }
    }

    private void uploadRgba8(
        ITexture texture,
        RectangleI paddedRect,
        int width,
        int height,
        ReadOnlySpan<byte> rgba8Pixels)
    {
        if (Padding == 0)
        {
            texture.SetData(paddedRect, rgba8Pixels);
            return;
        }

        var totalBytes = checked(paddedRect.Width * paddedRect.Height * TextureValidation.BYTES_PER_PIXEL);
        var rented = ArrayPool<byte>.Shared.Rent(totalBytes);

        try
        {
            var dest = rented.AsSpan(0, totalBytes);
            dest.Clear();

            var srcRowBytes = width * TextureValidation.BYTES_PER_PIXEL;
            var dstRowBytes = paddedRect.Width * TextureValidation.BYTES_PER_PIXEL;
            var horizontalPadBytes = Padding * TextureValidation.BYTES_PER_PIXEL;

            for (var y = 0; y < height; y++)
            {
                var srcRow = rgba8Pixels.Slice(y * srcRowBytes, srcRowBytes);
                var dstOffset = ((y + Padding) * dstRowBytes) + horizontalPadBytes;
                srcRow.CopyTo(dest.Slice(dstOffset, srcRowBytes));
            }

            texture.SetData(paddedRect, dest);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private void uploadAlphaMask(
        ITexture texture,
        RectangleI paddedRect,
        int width,
        int height,
        ReadOnlySpan<byte> alphaCoverage)
    {
        var totalBytes = checked(paddedRect.Width * paddedRect.Height * TextureValidation.BYTES_PER_PIXEL);
        var rented = ArrayPool<byte>.Shared.Rent(totalBytes);

        try
        {
            var dest = rented.AsSpan(0, totalBytes);

            if (Padding > 0)
                dest.Clear();

            var dstRowBytes = paddedRect.Width * TextureValidation.BYTES_PER_PIXEL;
            var horizontalPadBytes = Padding * TextureValidation.BYTES_PER_PIXEL;

            for (var y = 0; y < height; y++)
            {
                var srcRowOffset = y * width;
                var dstRowOffset = ((y + Padding) * dstRowBytes) + horizontalPadBytes;

                for (var x = 0; x < width; x++)
                {
                    var dstIndex = dstRowOffset + (x * TextureValidation.BYTES_PER_PIXEL);
                    dest[dstIndex] = 255;
                    dest[dstIndex + 1] = 255;
                    dest[dstIndex + 2] = 255;
                    dest[dstIndex + 3] = alphaCoverage[srcRowOffset + x];
                }
            }

            texture.SetData(paddedRect, dest);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private sealed class SkylinePage
    {
        private readonly int pageWidth;
        private readonly int pageHeight;
        private readonly List<SkylineNode> nodes = new(16);

        public SkylinePage(ITexture texture, int pageWidth, int pageHeight)
        {
            Texture = texture;
            this.pageWidth = pageWidth;
            this.pageHeight = pageHeight;
            nodes.Add(new SkylineNode(0, 0, pageWidth));
        }

        public ITexture Texture { get; }

        public bool TryFindPlacement(int width, int height, out int bestX, out int bestY, out int bestIndex)
        {
            var bestHeight = int.MaxValue;
            var bestWidth = int.MaxValue;
            bestIndex = -1;
            bestX = 0;
            bestY = 0;

            var span = CollectionsMarshal.AsSpan(nodes);

            for (var i = 0; i < span.Length; i++)
            {
                if (!tryComputeFitY(span, i, width, height, out var y))
                    continue;

                var topY = y + height;

                if (topY < bestHeight || (topY == bestHeight && span[i].Width < bestWidth))
                {
                    bestHeight = topY;
                    bestWidth = span[i].Width;
                    bestIndex = i;
                    bestX = span[i].X;
                    bestY = y;
                }
            }

            return bestIndex >= 0;
        }

        public void CommitPlacement(int nodeIndex, int x, int y, int width, int height)
        {
            var newNode = new SkylineNode(x, y + height, width);
            nodes.Insert(nodeIndex, newNode);

            for (var i = nodeIndex + 1; i < nodes.Count; i++)
            {
                var previousRight = nodes[i - 1].X + nodes[i - 1].Width;

                if (nodes[i].X < previousRight)
                {
                    var shrink = previousRight - nodes[i].X;
                    var updated = nodes[i];
                    updated.X += shrink;
                    updated.Width -= shrink;

                    if (updated.Width <= 0)
                    {
                        nodes.RemoveAt(i);
                        i--;
                    }
                    else
                    {
                        nodes[i] = updated;
                        break;
                    }
                }
                else
                {
                    break;
                }
            }

            // Merge adjacent skyline segments that share the same height.
            for (var i = 0; i < nodes.Count - 1; i++)
            {
                if (nodes[i].Y == nodes[i + 1].Y)
                {
                    var merged = nodes[i];
                    merged.Width += nodes[i + 1].Width;
                    nodes[i] = merged;
                    nodes.RemoveAt(i + 1);
                    i--;
                }
            }
        }

        private bool tryComputeFitY(ReadOnlySpan<SkylineNode> span, int startIndex, int width, int height, out int y)
        {
            var x = span[startIndex].X;

            if (x + width > pageWidth)
            {
                y = 0;
                return false;
            }

            var remainingWidth = width;
            var maxY = span[startIndex].Y;
            var index = startIndex;

            while (remainingWidth > 0)
            {
                if (index >= span.Length)
                {
                    y = 0;
                    return false;
                }

                maxY = Math.Max(maxY, span[index].Y);

                if (maxY + height > pageHeight)
                {
                    y = 0;
                    return false;
                }

                remainingWidth -= span[index].Width;
                index++;
            }

            y = maxY;
            return true;
        }

        private struct SkylineNode
        {
            public SkylineNode(int x, int y, int width)
            {
                X = x;
                Y = y;
                Width = width;
            }

            public int X;
            public int Y;
            public int Width;
        }
    }
}
