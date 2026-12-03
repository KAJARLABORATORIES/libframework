using System.Buffers;
using System.Numerics;
using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text.Rasterization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Dynamically rasterizes TrueType (<c>.ttf</c>) and CFF OpenType (<c>.otf</c>) glyphs on demand into an owned
/// multi-page <see cref="TextureAtlas"/> with straight RGBA8 <c>(255, 255, 255, coverage)</c> pixels, em-normalized
/// metrics, and zero-allocation cached lookups.
/// </summary>
/// <remarks>
/// Runtime TrueType/OpenType parsing targets trusted application and game assets (consistent with upstream
/// <c>stb_truetype</c>), while guarding input bounds and logging malformed font data cleanly.
/// </remarks>
public sealed partial class RasterizedFontAtlas : IFontAtlas
{
    private static readonly string[] probed_extensions = [".ttf", ".otf"];

    private readonly IFontRasterizer rasterizer;
    private readonly TextureAtlas atlas;
    private readonly ILogger logger;
    private readonly Lock syncLock = new();
    private readonly Dictionary<ulong, GlyphMetrics> glyphCache = [];
    private readonly Dictionary<int, GlyphMetrics> fallbackCache = [];
    private readonly HashSet<int> missingCodepoints = [];
    private int disposed;

    internal RasterizedFontAtlas(
        IFontRasterizer rasterizer,
        TextureAtlas atlas,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(rasterizer);
        ArgumentNullException.ThrowIfNull(atlas);

        this.rasterizer = rasterizer;
        this.atlas = atlas;
        this.logger = logger ?? NullLogger.Instance;
        Metrics = rasterizer.Metrics;
    }

    /// <inheritdoc />
    public GlyphAtlasKind Kind => GlyphAtlasKind.Rasterized;

    /// <inheritdoc />
    public FontMetrics Metrics { get; }

    /// <summary>
    /// Gets the width of each underlying atlas page texture in pixels.
    /// </summary>
    public int PageWidth => atlas.PageWidth;

    /// <summary>
    /// Gets the height of each underlying atlas page texture in pixels.
    /// </summary>
    public int PageHeight => atlas.PageHeight;

    /// <summary>
    /// Gets the number of GPU atlas texture pages currently allocated by this font atlas.
    /// </summary>
    public int PageCount => atlas.PageCount;

    /// <summary>
    /// Gets the number of unique <c>(codepoint, quantizedPixelSize)</c> glyphs currently cached in this atlas.
    /// </summary>
    public int CachedGlyphCount
    {
        get
        {
            lock (syncLock)
                return glyphCache.Count;
        }
    }

    /// <summary>
    /// Gets the backing GPU texture for the specified zero-based <paramref name="pageIndex"/>.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The <see cref="ITexture"/> owned by this atlas for <paramref name="pageIndex"/>.</returns>
    /// <exception cref="ObjectDisposedException">This atlas has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is outside <c>[0, PageCount)</c>.</exception>
    public ITexture GetPage(int pageIndex)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return atlas.GetPage(pageIndex);
    }

    /// <summary>
    /// Synchronously loads a TrueType or OpenType font from <paramref name="resources"/> (probing the exact path
    /// first, then <c>.ttf</c> and <c>.otf</c>) and creates an on-demand rasterized font atlas backed by
    /// <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The renderer used to allocate and upload GPU atlas page textures.</param>
    /// <param name="resources">The resource provider queried for the font bytes.</param>
    /// <param name="path">The relative resource path (with or without a <c>.ttf</c> or <c>.otf</c> suffix).</param>
    /// <param name="pageWidth">Width of each atlas page texture in pixels.</param>
    /// <param name="pageHeight">Height of each atlas page texture in pixels.</param>
    /// <param name="padding">Transparent gutter padding in pixels around each packed glyph. Defaults to <c>1</c>.</param>
    /// <param name="logger">Optional logger for reporting malformed font data or rasterization failures.</param>
    /// <returns>
    /// A newly created <see cref="RasterizedFontAtlas"/> owning its atlas pages, or <see langword="null"/> if the
    /// resource is missing or fails validation.
    /// </returns>
    public static RasterizedFontAtlas? TryLoad(
        IRenderer renderer,
        IResourceProvider resources,
        string path,
        int pageWidth = TextureAtlas.DEFAULT_PAGE_SIZE,
        int pageHeight = TextureAtlas.DEFAULT_PAGE_SIZE,
        int padding = TextureAtlas.DEFAULT_PADDING,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(resources);

        var normalized = ResourcePath.TryNormalize(path, nameof(path));

        if (normalized is null)
            return null;

        if (!tryReadCandidateBytes(resources, normalized, out var resolvedPath, out var fontBytes))
            return null;

        return createFromOwnedBytes(renderer, fontBytes, resolvedPath, pageWidth, pageHeight, padding, logger);
    }

    /// <summary>
    /// Asynchronously loads a TrueType or OpenType font from <paramref name="resources"/> (probing the exact path
    /// first, then <c>.ttf</c> and <c>.otf</c>) and creates an on-demand rasterized font atlas backed by
    /// <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The renderer used to allocate and upload GPU atlas page textures.</param>
    /// <param name="resources">The resource provider queried for the font bytes.</param>
    /// <param name="path">The relative resource path (with or without a <c>.ttf</c> or <c>.otf</c> suffix).</param>
    /// <param name="pageWidth">Width of each atlas page texture in pixels.</param>
    /// <param name="pageHeight">Height of each atlas page texture in pixels.</param>
    /// <param name="padding">Transparent gutter padding in pixels around each packed glyph. Defaults to <c>1</c>.</param>
    /// <param name="logger">Optional logger for reporting malformed font data or rasterization failures.</param>
    /// <param name="cancellationToken">A token that cancels asynchronous resource reads.</param>
    /// <returns>
    /// A task producing a newly created <see cref="RasterizedFontAtlas"/> owning its atlas pages, or
    /// <see langword="null"/> if the resource is missing or fails validation.
    /// </returns>
    public static Task<RasterizedFontAtlas?> TryLoadAsync(
        IRenderer renderer,
        IResourceProvider resources,
        string path,
        int pageWidth = TextureAtlas.DEFAULT_PAGE_SIZE,
        int pageHeight = TextureAtlas.DEFAULT_PAGE_SIZE,
        int padding = TextureAtlas.DEFAULT_PADDING,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(resources);

        var normalized = ResourcePath.TryNormalize(path, nameof(path));

        if (normalized is null)
        {
            return cancellationToken.IsCancellationRequested
                ? Task.FromCanceled<RasterizedFontAtlas?>(cancellationToken)
                : Task.FromResult<RasterizedFontAtlas?>(null);
        }

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<RasterizedFontAtlas?>(cancellationToken);

        return tryLoadCoreAsync(renderer, resources, normalized, pageWidth, pageHeight, padding, logger, cancellationToken);
    }

    /// <summary>
    /// Loads a TrueType or OpenType font directly from raw font bytes and creates an on-demand rasterized font atlas
    /// backed by <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The renderer used to allocate and upload GPU atlas page textures.</param>
    /// <param name="fontData">The raw <c>.ttf</c> or <c>.otf</c> font bytes.</param>
    /// <param name="pageWidth">Width of each atlas page texture in pixels.</param>
    /// <param name="pageHeight">Height of each atlas page texture in pixels.</param>
    /// <param name="padding">Transparent gutter padding in pixels around each packed glyph. Defaults to <c>1</c>.</param>
    /// <param name="logger">Optional logger for reporting malformed font data or rasterization failures.</param>
    /// <returns>
    /// A newly created <see cref="RasterizedFontAtlas"/> owning its atlas pages, or <see langword="null"/> if
    /// <paramref name="fontData"/> is malformed.
    /// </returns>
    public static RasterizedFontAtlas? TryLoad(
        IRenderer renderer,
        ReadOnlySpan<byte> fontData,
        int pageWidth = TextureAtlas.DEFAULT_PAGE_SIZE,
        int pageHeight = TextureAtlas.DEFAULT_PAGE_SIZE,
        int padding = TextureAtlas.DEFAULT_PADDING,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        var effectiveLogger = logger ?? NullLogger.Instance;
        StbTrueTypeRasterizer rasterizer;

        try
        {
            rasterizer = StbTrueTypeRasterizer.Create(fontData);
        }
        catch (InvalidDataException ex)
        {
            logFontParseFailure(effectiveLogger, "<memory>", ex);
            return null;
        }

        return createFromRasterizer(renderer, rasterizer, pageWidth, pageHeight, padding, effectiveLogger);
    }

    /// <inheritdoc />
    public bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        validateFontSize(fontSize);

        var quantizedSize = quantizeFontSize(fontSize);
        var key = packGlyphKey(codepoint.Value, quantizedSize);

        lock (syncLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (glyphCache.TryGetValue(key, out var cachedMetrics))
            {
                glyph = buildResolvedGlyph(in cachedMetrics);
                return true;
            }

            if (missingCodepoints.Contains(codepoint.Value))
            {
                glyph = default;
                return false;
            }

            if (!rasterizer.TryFindGlyphIndex(codepoint, out var glyphIndex))
            {
                missingCodepoints.Add(codepoint.Value);
                glyph = default;
                return false;
            }

            if (!tryRasterizeAndPackLocked(glyphIndex, quantizedSize, out var metrics))
            {
                glyph = default;
                return false;
            }

            glyphCache[key] = metrics;
            glyph = buildResolvedGlyph(in metrics);
            return true;
        }
    }

    /// <inheritdoc />
    public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        validateFontSize(fontSize);

        if (!rasterizer.HasFallbackGlyph)
        {
            glyph = default;
            return false;
        }

        var quantizedSize = quantizeFontSize(fontSize);

        lock (syncLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (fallbackCache.TryGetValue(quantizedSize, out var cachedMetrics))
            {
                glyph = buildResolvedGlyph(in cachedMetrics);
                return true;
            }

            if (!tryRasterizeAndPackLocked(rasterizer.FallbackGlyphIndex, quantizedSize, out var metrics))
            {
                glyph = default;
                return false;
            }

            fallbackCache[quantizedSize] = metrics;
            glyph = buildResolvedGlyph(in metrics);
            return true;
        }
    }

    /// <inheritdoc />
    public float GetKerning(Rune left, Rune right)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        lock (syncLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            return rasterizer.GetKerning(left, right);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (syncLock)
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            glyphCache.Clear();
            fallbackCache.Clear();
            missingCodepoints.Clear();
        }

        atlas.Dispose();
        rasterizer.Dispose();
    }

    private ResolvedGlyph buildResolvedGlyph(in GlyphMetrics metrics)
    {
        var texture = metrics.HasVisualBounds ? atlas.GetPage(metrics.PageIndex) : null;
        return new ResolvedGlyph(metrics, texture, GlyphAtlasKind.Rasterized);
    }

    private bool tryRasterizeAndPackLocked(int glyphIndex, int pixelSize, out GlyphMetrics metrics)
    {
        RasterizedGlyphData measured;

        try
        {
            measured = rasterizer.MeasureGlyph(glyphIndex, pixelSize);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logGlyphRasterizationFailure(logger, glyphIndex, pixelSize, ex);
            metrics = default;
            return false;
        }

        if (!measured.HasVisualBitmap)
        {
            metrics = new GlyphMetrics(RectangleF.EMPTY, Vector2.Zero, Vector2.Zero, measured.XAdvance, pageIndex: 0);
            return true;
        }

        if (measured.BitmapWidth > atlas.MaxRegionWidth || measured.BitmapHeight > atlas.MaxRegionHeight)
        {
            logGlyphExceedsAtlasPage(
                logger,
                glyphIndex,
                pixelSize,
                measured.BitmapWidth,
                measured.BitmapHeight,
                atlas.MaxRegionWidth,
                atlas.MaxRegionHeight);
            metrics = default;
            return false;
        }

        var coverageBytes = checked((long)measured.BitmapWidth * measured.BitmapHeight);

        if (coverageBytes > Array.MaxLength)
        {
            logGlyphExceedsAtlasPage(
                logger,
                glyphIndex,
                pixelSize,
                measured.BitmapWidth,
                measured.BitmapHeight,
                atlas.MaxRegionWidth,
                atlas.MaxRegionHeight);
            metrics = default;
            return false;
        }

        var byteCount = (int)coverageBytes;
        var rented = ArrayPool<byte>.Shared.Rent(byteCount);

        try
        {
            rented.AsSpan(0, byteCount).Clear();

            bool rasterized;

            try
            {
                rasterized = rasterizer.TryRasterizeGlyph(glyphIndex, pixelSize, rented, measured.BitmapWidth);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logGlyphRasterizationFailure(logger, glyphIndex, pixelSize, ex);
                metrics = default;
                return false;
            }

            if (!rasterized)
            {
                metrics = new GlyphMetrics(RectangleF.EMPTY, Vector2.Zero, Vector2.Zero, measured.XAdvance, pageIndex: 0);
                return true;
            }

            if (!atlas.TryAddAlphaMask(measured.BitmapWidth, measured.BitmapHeight, rented.AsSpan(0, byteCount), out var region))
            {
                logAtlasPackFailure(logger, glyphIndex, pixelSize, measured.BitmapWidth, measured.BitmapHeight);
                metrics = default;
                return false;
            }

            var invPixelSize = 1f / pixelSize;
            var offset = new Vector2(measured.OffsetX * invPixelSize, measured.OffsetY * invPixelSize);
            var size = new Vector2(measured.BitmapWidth * invPixelSize, measured.BitmapHeight * invPixelSize);

            metrics = new GlyphMetrics(region.TextureCoords, offset, size, measured.XAdvance, region.PageIndex);
            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static async Task<RasterizedFontAtlas?> tryLoadCoreAsync(
        IRenderer renderer,
        IResourceProvider resources,
        string normalizedPath,
        int pageWidth,
        int pageHeight,
        int padding,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        var (resolvedPath, fontBytes) = await tryReadCandidateBytesAsync(resources, normalizedPath, cancellationToken)
            .ConfigureAwait(false);

        if (fontBytes is null)
            return null;

        cancellationToken.ThrowIfCancellationRequested();

        return createFromOwnedBytes(renderer, fontBytes, resolvedPath, pageWidth, pageHeight, padding, logger);
    }

    private static bool tryReadCandidateBytes(
        IResourceProvider resources,
        string normalizedPath,
        out string resolvedPath,
        out byte[] fontBytes)
    {
        var exact = resources.GetBytes(normalizedPath);

        if (exact is not null)
        {
            resolvedPath = normalizedPath;
            fontBytes = exact;
            return true;
        }

        if (!hasProbedExtension(normalizedPath))
        {
            for (var i = 0; i < probed_extensions.Length; i++)
            {
                var candidate = string.Concat(normalizedPath, probed_extensions[i]);
                var bytes = resources.GetBytes(candidate);

                if (bytes is not null)
                {
                    resolvedPath = candidate;
                    fontBytes = bytes;
                    return true;
                }
            }
        }

        resolvedPath = string.Empty;
        fontBytes = [];
        return false;
    }

    private static async Task<(string ResolvedPath, byte[]? Bytes)> tryReadCandidateBytesAsync(
        IResourceProvider resources,
        string normalizedPath,
        CancellationToken cancellationToken)
    {
        var exact = await resources.GetBytesAsync(normalizedPath, cancellationToken).ConfigureAwait(false);

        if (exact is not null)
            return (normalizedPath, exact);

        if (!hasProbedExtension(normalizedPath))
        {
            for (var i = 0; i < probed_extensions.Length; i++)
            {
                var candidate = string.Concat(normalizedPath, probed_extensions[i]);
                var bytes = await resources.GetBytesAsync(candidate, cancellationToken).ConfigureAwait(false);

                if (bytes is not null)
                    return (candidate, bytes);
            }
        }

        return (string.Empty, null);
    }

    private static bool hasProbedExtension(string path)
    {
        for (var i = 0; i < probed_extensions.Length; i++)
        {
            if (path.EndsWith(probed_extensions[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static RasterizedFontAtlas? createFromOwnedBytes(
        IRenderer renderer,
        byte[] fontBytes,
        string resourceName,
        int pageWidth,
        int pageHeight,
        int padding,
        ILogger? logger)
    {
        var effectiveLogger = logger ?? NullLogger.Instance;
        StbTrueTypeRasterizer rasterizer;

        try
        {
            rasterizer = StbTrueTypeRasterizer.CreateOwned(fontBytes);
        }
        catch (InvalidDataException ex)
        {
            logFontParseFailure(effectiveLogger, resourceName, ex);
            return null;
        }

        return createFromRasterizer(renderer, rasterizer, pageWidth, pageHeight, padding, effectiveLogger);
    }

    private static RasterizedFontAtlas createFromRasterizer(
        IRenderer renderer,
        StbTrueTypeRasterizer rasterizer,
        int pageWidth,
        int pageHeight,
        int padding,
        ILogger logger)
    {
        try
        {
            var atlas = new TextureAtlas(renderer, pageWidth, pageHeight, padding);
            return new RasterizedFontAtlas(rasterizer, atlas, logger);
        }
        catch
        {
            rasterizer.Dispose();
            throw;
        }
    }

    private static int quantizeFontSize(float fontSize)
    {
        var rounded = MathF.Round(fontSize, MidpointRounding.AwayFromZero);

        if (rounded <= 1f)
            return 1;

        if (rounded >= int.MaxValue)
            return int.MaxValue;

        return (int)rounded;
    }

    private static ulong packGlyphKey(int codepoint, int quantizedPixelSize)
        => ((ulong)(uint)quantizedPixelSize << 32) | (uint)codepoint;

    private static void validateFontSize(float fontSize)
    {
        if (!float.IsFinite(fontSize) || fontSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fontSize),
                fontSize,
                "Font size must be finite and positive.");
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to load rasterized font '{ResourceName}'")]
    private static partial void logFontParseFailure(ILogger logger, string resourceName, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to rasterize glyph index {GlyphIndex} at {PixelSize}px")]
    private static partial void logGlyphRasterizationFailure(ILogger logger, int glyphIndex, int pixelSize, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Rasterized glyph index {GlyphIndex} at {PixelSize}px ({GlyphWidth}x{GlyphHeight}) exceeds maximum atlas page region ({MaxWidth}x{MaxHeight})")]
    private static partial void logGlyphExceedsAtlasPage(
        ILogger logger,
        int glyphIndex,
        int pixelSize,
        int glyphWidth,
        int glyphHeight,
        int maxWidth,
        int maxHeight);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to pack rasterized glyph index {GlyphIndex} at {PixelSize}px ({GlyphWidth}x{GlyphHeight}) into texture atlas")]
    private static partial void logAtlasPackFailure(
        ILogger logger,
        int glyphIndex,
        int pixelSize,
        int glyphWidth,
        int glyphHeight);
}
