using System.Text;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Decoding;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Multi-channel signed distance field (MSDF / MTSDF) font atlas loaded from a
/// <c>msdf-atlas-gen</c> JSON metadata file and paired PNG texture.
/// </summary>
public sealed partial class MsdfFontAtlas : IFontAtlas
{
    private readonly ITexture texture;
    private readonly Dictionary<int, GlyphMetrics> glyphs;
    private readonly Dictionary<ulong, float>? kerningPairs;
    private readonly bool hasFallbackGlyph;
    private readonly GlyphMetrics fallbackGlyph;
    private int disposed;

    private MsdfFontAtlas(ITexture texture, in ParsedMsdfAtlasMetadata metadata)
    {
        this.texture = texture;
        Metrics = metadata.Metrics;
        RenderParameters = metadata.RenderParameters;
        glyphs = metadata.Glyphs;
        hasFallbackGlyph = metadata.HasFallbackGlyph;
        fallbackGlyph = metadata.FallbackGlyph;
        kerningPairs = metadata.KerningPairs;
    }

    /// <inheritdoc />
    public GlyphAtlasKind Kind => GlyphAtlasKind.Msdf;

    /// <inheritdoc />
    public FontMetrics Metrics { get; }

    /// <summary>
    /// Gets the MSDF fragment shader parameters derived from this atlas's metadata.
    /// </summary>
    public MsdfRenderParameters RenderParameters { get; }

    /// <summary>
    /// Gets the owned GPU atlas texture backing this font face.
    /// </summary>
    /// <exception cref="ObjectDisposedException">This atlas has been disposed.</exception>
    public ITexture Texture
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            return texture;
        }
    }

    /// <summary>
    /// Gets the number of Unicode glyphs indexed by this atlas.
    /// </summary>
    public int GlyphCount => glyphs.Count;

    /// <summary>
    /// Gets the number of non-zero pairwise kerning entries stored in this atlas.
    /// </summary>
    public int KerningPairCount => kerningPairs?.Count ?? 0;

    /// <summary>
    /// Synchronously loads an MSDF font atlas (<c>&lt;basePath&gt;.json</c> + <c>&lt;basePath&gt;.png</c>) from
    /// <paramref name="resources"/> and uploads its texture via <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The renderer used to create and upload the atlas GPU texture.</param>
    /// <param name="resources">The resource provider queried for the JSON metadata and PNG atlas texture.</param>
    /// <param name="basePath">
    /// The relative resource base path (with or without a <c>.json</c> or <c>.png</c> suffix).
    /// </param>
    /// <param name="logger">Optional logger for reporting malformed metadata or image decoding errors.</param>
    /// <returns>
    /// A newly created <see cref="MsdfFontAtlas"/> owning its GPU texture, or <see langword="null"/> if either
    /// resource is missing or fails validation/decoding.
    /// </returns>
    public static MsdfFontAtlas? TryLoad(
        IRenderer renderer,
        IResourceProvider resources,
        string basePath,
        ILogger? logger = null)
        => TryLoad(renderer, resources, basePath, new StbImageDecoder(), logger);

    /// <summary>
    /// Asynchronously loads an MSDF font atlas (<c>&lt;basePath&gt;.json</c> + <c>&lt;basePath&gt;.png</c>) from
    /// <paramref name="resources"/> and uploads its texture via <paramref name="renderer"/>.
    /// </summary>
    /// <param name="renderer">The renderer used to create and upload the atlas GPU texture.</param>
    /// <param name="resources">The resource provider queried for the JSON metadata and PNG atlas texture.</param>
    /// <param name="basePath">
    /// The relative resource base path (with or without a <c>.json</c> or <c>.png</c> suffix).
    /// </param>
    /// <param name="logger">Optional logger for reporting malformed metadata or image decoding errors.</param>
    /// <param name="cancellationToken">A token that cancels asynchronous resource reads.</param>
    /// <returns>
    /// A task producing a newly created <see cref="MsdfFontAtlas"/> owning its GPU texture, or
    /// <see langword="null"/> if either resource is missing or fails validation/decoding.
    /// </returns>
    public static Task<MsdfFontAtlas?> TryLoadAsync(
        IRenderer renderer,
        IResourceProvider resources,
        string basePath,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
        => TryLoadAsync(renderer, resources, basePath, new StbImageDecoder(), logger, cancellationToken);

    /// <summary>
    /// Loads an MSDF font atlas directly from raw UTF-8 JSON metadata and encoded PNG image bytes.
    /// </summary>
    /// <param name="renderer">The renderer used to create and upload the atlas GPU texture.</param>
    /// <param name="metadataJsonUtf8">The raw UTF-8 <c>msdf-atlas-gen</c> JSON metadata bytes.</param>
    /// <param name="atlasImageBytes">The encoded PNG atlas image bytes.</param>
    /// <param name="logger">Optional logger for reporting malformed metadata or image decoding errors.</param>
    /// <returns>
    /// A newly created <see cref="MsdfFontAtlas"/> owning its GPU texture, or <see langword="null"/> if the
    /// metadata or image data is malformed.
    /// </returns>
    public static MsdfFontAtlas? TryLoad(
        IRenderer renderer,
        ReadOnlySpan<byte> metadataJsonUtf8,
        ReadOnlySpan<byte> atlasImageBytes,
        ILogger? logger = null)
        => TryLoad(renderer, metadataJsonUtf8, atlasImageBytes, new StbImageDecoder(), logger);

    internal static MsdfFontAtlas? TryLoad(
        IRenderer renderer,
        IResourceProvider resources,
        string basePath,
        IImageDecoder decoder,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(decoder);

        if (!tryResolveAtlasPaths(basePath, out var metadataPath, out var imagePath))
            return null;

        var metadataBytes = resources.GetBytes(metadataPath);

        if (metadataBytes is null)
            return null;

        using var imageStream = resources.GetStream(imagePath);

        if (imageStream is null)
            return null;

        var effectiveLogger = logger ?? NullLogger.Instance;

        if (!tryParseMetadata(metadataBytes, metadataPath, effectiveLogger, out var metadata))
            return null;

        DecodedImage decoded;

        try
        {
            decoded = decoder.Decode(imageStream);
        }
        catch (InvalidDataException ex)
        {
            logImageDecodeFailure(effectiveLogger, imagePath, ex);
            return null;
        }

        return createAtlasFromDecodedImage(renderer, in metadata, in decoded, imagePath, effectiveLogger);
    }

    internal static Task<MsdfFontAtlas?> TryLoadAsync(
        IRenderer renderer,
        IResourceProvider resources,
        string basePath,
        IImageDecoder decoder,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(decoder);

        if (!tryResolveAtlasPaths(basePath, out var metadataPath, out var imagePath))
            return cancellationToken.IsCancellationRequested
                ? Task.FromCanceled<MsdfFontAtlas?>(cancellationToken)
                : Task.FromResult<MsdfFontAtlas?>(null);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<MsdfFontAtlas?>(cancellationToken);

        return tryLoadCoreAsync(renderer, resources, metadataPath, imagePath, decoder, logger ?? NullLogger.Instance, cancellationToken);
    }

    internal static MsdfFontAtlas? TryLoad(
        IRenderer renderer,
        ReadOnlySpan<byte> metadataJsonUtf8,
        ReadOnlySpan<byte> atlasImageBytes,
        IImageDecoder decoder,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(decoder);

        var effectiveLogger = logger ?? NullLogger.Instance;

        if (!tryParseMetadata(metadataJsonUtf8, "<memory>.json", effectiveLogger, out var metadata))
            return null;

        DecodedImage decoded;

        try
        {
            decoded = decoder.Decode(atlasImageBytes);
        }
        catch (InvalidDataException ex)
        {
            logImageDecodeFailure(effectiveLogger, "<memory>.png", ex);
            return null;
        }

        return createAtlasFromDecodedImage(renderer, in metadata, in decoded, "<memory>.png", effectiveLogger);
    }

    /// <inheritdoc />
    public bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        validateFontSize(fontSize);

        if (glyphs.TryGetValue(codepoint.Value, out var metrics))
        {
            glyph = new ResolvedGlyph(
                metrics,
                metrics.HasVisualBounds ? texture : null,
                GlyphAtlasKind.Msdf,
                RenderParameters);
            return true;
        }

        glyph = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        validateFontSize(fontSize);

        if (hasFallbackGlyph)
        {
            glyph = new ResolvedGlyph(
                fallbackGlyph,
                fallbackGlyph.HasVisualBounds ? texture : null,
                GlyphAtlasKind.Msdf,
                RenderParameters);
            return true;
        }

        glyph = default;
        return false;
    }

    /// <inheritdoc />
    public float GetKerning(Rune left, Rune right)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        if (kerningPairs is null)
            return 0f;

        var key = MsdfAtlasMetadataParser.PackKerningKey(left.Value, right.Value);
        return kerningPairs.TryGetValue(key, out var advance) ? advance : 0f;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        texture.Dispose();
    }

    private static async Task<MsdfFontAtlas?> tryLoadCoreAsync(
        IRenderer renderer,
        IResourceProvider resources,
        string metadataPath,
        string imagePath,
        IImageDecoder decoder,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var metadataBytes = await resources.GetBytesAsync(metadataPath, cancellationToken).ConfigureAwait(false);

        if (metadataBytes is null)
            return null;

        var imageBytes = await resources.GetBytesAsync(imagePath, cancellationToken).ConfigureAwait(false);

        if (imageBytes is null)
            return null;

        cancellationToken.ThrowIfCancellationRequested();

        if (!tryParseMetadata(metadataBytes, metadataPath, logger, out var metadata))
            return null;

        DecodedImage decoded;

        try
        {
            decoded = decoder.Decode(imageBytes);
        }
        catch (InvalidDataException ex)
        {
            logImageDecodeFailure(logger, imagePath, ex);
            return null;
        }

        return createAtlasFromDecodedImage(renderer, in metadata, in decoded, imagePath, logger);
    }

    private static bool tryResolveAtlasPaths(string basePath, out string metadataPath, out string imagePath)
    {
        var normalized = ResourcePath.TryNormalize(basePath, nameof(basePath));

        if (normalized is null)
        {
            metadataPath = string.Empty;
            imagePath = string.Empty;
            return false;
        }

        string stem;

        if (normalized.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            stem = normalized[..^5];
        else if (normalized.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            stem = normalized[..^4];
        else
            stem = normalized;

        if (stem.Length == 0 || stem[^1] == '/')
        {
            metadataPath = string.Empty;
            imagePath = string.Empty;
            return false;
        }

        metadataPath = string.Concat(stem, ".json");
        imagePath = string.Concat(stem, ".png");
        return true;
    }

    private static bool tryParseMetadata(
        ReadOnlySpan<byte> metadataBytes,
        string resourceName,
        ILogger logger,
        out ParsedMsdfAtlasMetadata metadata)
    {
        try
        {
            metadata = MsdfAtlasMetadataParser.Parse(metadataBytes);
            return true;
        }
        catch (InvalidDataException ex)
        {
            logMetadataParseFailure(logger, resourceName, ex);
            metadata = default;
            return false;
        }
    }

    private static MsdfFontAtlas? createAtlasFromDecodedImage(
        IRenderer renderer,
        in ParsedMsdfAtlasMetadata metadata,
        in DecodedImage decoded,
        string imageResourceName,
        ILogger logger)
    {
        if (decoded.Width != metadata.RenderParameters.AtlasWidth
            || decoded.Height != metadata.RenderParameters.AtlasHeight)
        {
            logAtlasDimensionMismatch(
                logger,
                imageResourceName,
                metadata.RenderParameters.AtlasWidth,
                metadata.RenderParameters.AtlasHeight,
                decoded.Width,
                decoded.Height);
            return null;
        }

        var gpuTexture = renderer.CreateTexture(decoded.Width, decoded.Height);

        try
        {
            gpuTexture.SetData(decoded.Pixels);
            return new MsdfFontAtlas(gpuTexture, in metadata);
        }
        catch
        {
            gpuTexture.Dispose();
            throw;
        }
    }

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

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to parse MSDF atlas metadata '{ResourceName}'")]
    private static partial void logMetadataParseFailure(ILogger logger, string resourceName, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to decode MSDF atlas image '{ResourceName}'")]
    private static partial void logImageDecodeFailure(ILogger logger, string resourceName, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "MSDF atlas image '{ResourceName}' dimensions ({ActualWidth}x{ActualHeight}) do not match metadata ({ExpectedWidth}x{ExpectedHeight})")]
    private static partial void logAtlasDimensionMismatch(
        ILogger logger,
        string resourceName,
        int expectedWidth,
        int expectedHeight,
        int actualWidth,
        int actualHeight);
}
