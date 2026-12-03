using System.Diagnostics.CodeAnalysis;
using System.Text;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Thread-safe font registry and cache managing both MSDF and dynamically rasterized font atlases, ordered fallback
/// chains, lazy loading of the built-in <c>Inter</c> font family, concurrent async load coalescing, and deterministic
/// GPU atlas lifetime management.
/// </summary>
public sealed class FontCache : IFontStore, IDisposable
{
    private const string default_family_alias = "Default";
    private const string regular_weight = "Regular";
    private static readonly Task<IFontAtlas?> null_atlas_task = Task.FromResult<IFontAtlas?>(null);

    private readonly IRenderer renderer;
    private readonly IResourceProvider resources;
    private readonly ILogger logger;
    private readonly Lock cacheLock = new();
    private readonly Dictionary<FontFaceKey, CacheEntry> faces = [];
    private readonly Dictionary<FontFaceKey, string> lazyBuiltIns;
    private readonly Dictionary<InFlightLoadKey, Task<IFontAtlas?>> inFlight = [];
    private readonly Dictionary<FontFaceKey, TaskCompletionSource> inFlightLazy = [];
    private readonly List<FontFaceKey> fallbacks = [];

    private string defaultFamily = BuiltInInterFonts.FAMILY_NAME;
    private long cacheVersion;
    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="FontCache"/> class.
    /// </summary>
    /// <param name="renderer">The renderer used to allocate and upload GPU font atlas textures.</param>
    /// <param name="resources">
    /// The resource provider queried for font metadata, images, and TrueType/OpenType files. This cache does not take
    /// ownership of <paramref name="resources"/> and does not dispose it.
    /// </param>
    /// <param name="logger">Optional logger for reporting malformed font assets.</param>
    /// <param name="registerBuiltInFonts">
    /// When <see langword="true"/> (default), lazily registers all 18 embedded faces of the built-in <c>Inter</c>
    /// MSDF font family so each face is decoded and uploaded to the GPU only on first use.
    /// </param>
    public FontCache(
        IRenderer renderer,
        IResourceProvider resources,
        ILogger? logger = null,
        bool registerBuiltInFonts = true)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(resources);

        this.renderer = renderer;
        this.resources = resources;
        this.logger = logger ?? NullLogger.Instance;
        lazyBuiltIns = new Dictionary<FontFaceKey, string>(registerBuiltInFonts ? BuiltInInterFonts.FACES.Length : 0);

        if (registerBuiltInFonts)
        {
            for (var i = 0; i < BuiltInInterFonts.FACES.Length; i++)
            {
                var face = BuiltInInterFonts.FACES[i];
                var key = new FontFaceKey(BuiltInInterFonts.FAMILY_NAME, face.Weight, face.Italic);
                lazyBuiltIns[key] = face.ResourceBaseName;
            }
        }
    }

    /// <summary>
    /// Gets the configured default font family name (initially <see cref="FontUsage.DEFAULT_FAMILY"/>, i.e.
    /// <c>"Inter"</c>), used both as the target of the <c>"Default"</c> family alias and as the final family fallback.
    /// </summary>
    public string DefaultFamily
    {
        get
        {
            lock (cacheLock)
                return defaultFamily;
        }
    }

    /// <summary>
    /// Gets the number of currently loaded or explicitly registered font atlases held by this cache (excluding
    /// unmaterialized lazy built-in faces).
    /// </summary>
    public int LoadedAtlasCount
    {
        get
        {
            lock (cacheLock)
                return faces.Count;
        }
    }

    /// <summary>
    /// Sets the default font family resolved by the <c>"Default"</c> family alias and used as the final family
    /// fallback when primary and configured fallback families do not match.
    /// </summary>
    /// <param name="family">The default family name. Cannot be null, whitespace, or <c>"Default"</c>.</param>
    public void SetDefaultFamily(string family)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var normalized = family.Trim();

        if (string.Equals(normalized, default_family_alias, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Default family cannot be set to the 'Default' alias.", nameof(family));

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            defaultFamily = normalized;
        }
    }

    /// <summary>
    /// Registers an existing <see cref="IFontAtlas"/> under the specified family and style, replacing any previously
    /// registered or lazy built-in face for that key.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="atlas">The font atlas instance to register.</param>
    /// <param name="weight">
    /// Optional weight name (for example, <c>"Regular"</c>, <c>"Bold"</c>). <see langword="null"/> or whitespace
    /// normalizes to <c>"Regular"</c>.
    /// </param>
    /// <param name="italic">Whether this atlas represents an italic face.</param>
    /// <param name="takeOwnership">
    /// When <see langword="true"/> (default), <see cref="FontCache"/> disposes <paramref name="atlas"/> when replaced,
    /// removed, cleared, or when this cache is disposed.
    /// </param>
    public void Register(
        string family,
        IFontAtlas atlas,
        string? weight = null,
        bool italic = false,
        bool takeOwnership = true)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(atlas);

        var wrapped = new CachedFontAtlas(atlas, takeOwnership);
        CachedFontAtlas? replaced = null;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var key = new FontFaceKey(resolveFamilyAliasLocked(family), normalizeWeight(weight), italic);

            if (faces.TryGetValue(key, out var previous))
                replaced = previous.Atlas;

            lazyBuiltIns.Remove(key);
            faces[key] = new CacheEntry(wrapped, default);
        }

        if (replaced is not null && !ReferenceEquals(replaced.Underlying, wrapped.Underlying))
            replaced.ReleaseIfOwned();
    }

    /// <summary>
    /// Synchronously loads an MSDF font atlas (<c>&lt;basePath&gt;.json</c> + <c>&lt;basePath&gt;.png</c>) from this
    /// cache's <see cref="IResourceProvider"/> and registers it under the specified family and style.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="basePath">The relative resource path (with or without <c>.json</c> or <c>.png</c>).</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether this atlas represents an italic face.</param>
    /// <returns>
    /// A cache-owned <see cref="IFontAtlas"/>, or <see langword="null"/> if the resource is missing or malformed.
    /// </returns>
    public IFontAtlas? LoadMsdf(
        string family,
        string basePath,
        string? weight = null,
        bool italic = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var normalizedBase = normalizeMsdfBasePath(basePath);

        if (normalizedBase is null)
            return null;

        var source = new LoadSourceDescriptor(FontLoadKind.Msdf, normalizedBase, 0, 0, 0);
        FontFaceKey key;
        long expectedVersion;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            key = new FontFaceKey(resolveFamilyAliasLocked(family), normalizeWeight(weight), italic);

            if (faces.TryGetValue(key, out var existing) && existing.Source.Equals(source))
                return existing.Atlas;

            expectedVersion = cacheVersion;
        }

        var loaded = MsdfFontAtlas.TryLoad(renderer, resources, normalizedBase, logger);

        if (loaded is null)
            return null;

        return commitLoadedAtlas(key, loaded, in source, expectedVersion);
    }

    /// <summary>
    /// Asynchronously loads an MSDF font atlas (<c>&lt;basePath&gt;.json</c> + <c>&lt;basePath&gt;.png</c>) from this
    /// cache's <see cref="IResourceProvider"/> and registers it under the specified family and style, coalescing
    /// concurrent requests for the same face and path into a single decode and GPU upload.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="basePath">The relative resource path (with or without <c>.json</c> or <c>.png</c>).</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether this atlas represents an italic face.</param>
    /// <param name="cancellationToken">
    /// Cancels waiting for this caller without aborting a shared in-flight load for other callers.
    /// </param>
    /// <returns>
    /// A task producing a cache-owned <see cref="IFontAtlas"/>, or <see langword="null"/> if the resource is missing
    /// or malformed.
    /// </returns>
    public Task<IFontAtlas?> LoadMsdfAsync(
        string family,
        string basePath,
        string? weight = null,
        bool italic = false,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var normalizedBase = normalizeMsdfBasePath(basePath);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<IFontAtlas?>(cancellationToken);

        if (normalizedBase is null)
            return null_atlas_task;

        var source = new LoadSourceDescriptor(FontLoadKind.Msdf, normalizedBase, 0, 0, 0);

        return loadSharedAsync(family, weight, italic, in source, cancellationToken);
    }

    /// <summary>
    /// Synchronously loads a TrueType or OpenType font from this cache's <see cref="IResourceProvider"/> (probing the
    /// exact path first, then <c>.ttf</c> and <c>.otf</c>) and registers a <see cref="RasterizedFontAtlas"/> under
    /// the specified family and style.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="path">The relative resource path (with or without <c>.ttf</c> or <c>.otf</c>).</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether this atlas represents an italic face.</param>
    /// <param name="pageWidth">Width of each dynamic atlas page in pixels.</param>
    /// <param name="pageHeight">Height of each dynamic atlas page in pixels.</param>
    /// <param name="padding">Transparent gutter padding in pixels around each packed glyph.</param>
    /// <returns>
    /// A cache-owned <see cref="IFontAtlas"/>, or <see langword="null"/> if the resource is missing or malformed.
    /// </returns>
    public IFontAtlas? LoadTrueType(
        string family,
        string path,
        string? weight = null,
        bool italic = false,
        int pageWidth = TextureAtlas.DEFAULT_PAGE_SIZE,
        int pageHeight = TextureAtlas.DEFAULT_PAGE_SIZE,
        int padding = TextureAtlas.DEFAULT_PADDING)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var normalizedPath = ResourcePath.TryNormalize(path, nameof(path));

        if (normalizedPath is null)
            return null;

        var source = new LoadSourceDescriptor(FontLoadKind.TrueType, normalizedPath, pageWidth, pageHeight, padding);
        FontFaceKey key;
        long expectedVersion;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            key = new FontFaceKey(resolveFamilyAliasLocked(family), normalizeWeight(weight), italic);

            if (faces.TryGetValue(key, out var existing) && existing.Source.Equals(source))
                return existing.Atlas;

            expectedVersion = cacheVersion;
        }

        var loaded = RasterizedFontAtlas.TryLoad(renderer, resources, normalizedPath, pageWidth, pageHeight, padding, logger);

        if (loaded is null)
            return null;

        return commitLoadedAtlas(key, loaded, in source, expectedVersion);
    }

    /// <summary>
    /// Asynchronously loads a TrueType or OpenType font from this cache's <see cref="IResourceProvider"/> and
    /// registers a <see cref="RasterizedFontAtlas"/> under the specified family and style, coalescing concurrent
    /// requests for the same face and path.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="path">The relative resource path (with or without <c>.ttf</c> or <c>.otf</c>).</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether this atlas represents an italic face.</param>
    /// <param name="pageWidth">Width of each dynamic atlas page in pixels.</param>
    /// <param name="pageHeight">Height of each dynamic atlas page in pixels.</param>
    /// <param name="padding">Transparent gutter padding in pixels around each packed glyph.</param>
    /// <param name="cancellationToken">
    /// Cancels waiting for this caller without aborting a shared in-flight load for other callers.
    /// </param>
    /// <returns>
    /// A task producing a cache-owned <see cref="IFontAtlas"/>, or <see langword="null"/> if the resource is missing
    /// or malformed.
    /// </returns>
    public Task<IFontAtlas?> LoadTrueTypeAsync(
        string family,
        string path,
        string? weight = null,
        bool italic = false,
        int pageWidth = TextureAtlas.DEFAULT_PAGE_SIZE,
        int pageHeight = TextureAtlas.DEFAULT_PAGE_SIZE,
        int padding = TextureAtlas.DEFAULT_PADDING,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var normalizedPath = ResourcePath.TryNormalize(path, nameof(path));

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<IFontAtlas?>(cancellationToken);

        if (normalizedPath is null)
            return null_atlas_task;

        var source = new LoadSourceDescriptor(FontLoadKind.TrueType, normalizedPath, pageWidth, pageHeight, padding);

        return loadSharedAsync(family, weight, italic, in source, cancellationToken);
    }

    /// <summary>
    /// Appends a font family and style to the ordered fallback chain consulted when a primary font face is missing or
    /// does not contain a requested glyph. Duplicate entries are ignored.
    /// </summary>
    /// <param name="family">The fallback family name (case-insensitive).</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether to prefer an italic face for this fallback entry.</param>
    public void AddFallback(string family, string? weight = null, bool italic = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var key = createFaceKey(family, weight, italic);

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            for (var i = 0; i < fallbacks.Count; i++)
            {
                if (fallbacks[i].Equals(key))
                    return;
            }

            fallbacks.Add(key);
        }
    }

    /// <summary>
    /// Removes a previously configured fallback entry from the ordered fallback chain.
    /// </summary>
    /// <param name="family">The fallback family name.</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether the fallback entry specifies italic.</param>
    /// <returns><see langword="true"/> if a matching fallback entry was removed; otherwise, <see langword="false"/>.</returns>
    public bool RemoveFallback(string family, string? weight = null, bool italic = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        var key = createFaceKey(family, weight, italic);

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            for (var i = 0; i < fallbacks.Count; i++)
            {
                if (fallbacks[i].Equals(key))
                {
                    fallbacks.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Removes all configured entries from the ordered fallback chain.
    /// </summary>
    public void ClearFallbacks()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            fallbacks.Clear();
        }
    }

    /// <summary>
    /// Attempts to retrieve an already loaded or registered font atlas for the exact family and style without
    /// triggering I/O, decoding, or lazy built-in materialization.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive).</param>
    /// <param name="atlas">When this method returns <see langword="true"/>, the cached font atlas.</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether to look up an italic face.</param>
    /// <returns><see langword="true"/> if a loaded atlas is cached for the exact key; otherwise, <see langword="false"/>.</returns>
    public bool TryGetCached(
        string family,
        [NotNullWhen(true)] out IFontAtlas? atlas,
        string? weight = null,
        bool italic = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var resolvedFamily = resolveFamilyAliasLocked(family);
            var key = new FontFaceKey(resolvedFamily, normalizeWeight(weight), italic);

            if (faces.TryGetValue(key, out var entry))
            {
                atlas = entry.Atlas;
                return true;
            }
        }

        atlas = null;
        return false;
    }

    /// <summary>
    /// Removes the font face registered under the specified family and style (whether already loaded or lazily
    /// registered) and disposes its underlying atlas if owned by this cache.
    /// </summary>
    /// <param name="family">The font family name.</param>
    /// <param name="weight">Optional weight name (<see langword="null"/> normalizes to <c>"Regular"</c>).</param>
    /// <param name="italic">Whether to remove the italic face.</param>
    /// <returns><see langword="true"/> if a face was removed; otherwise, <see langword="false"/>.</returns>
    public bool Remove(string family, string? weight = null, bool italic = false)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        CachedFontAtlas? atlasToRelease = null;
        var removed = false;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var resolvedFamily = resolveFamilyAliasLocked(family);
            var key = new FontFaceKey(resolvedFamily, normalizeWeight(weight), italic);

            if (faces.Remove(key, out var entry))
            {
                atlasToRelease = entry.Atlas;
                removed = true;
            }

            if (lazyBuiltIns.Remove(key))
                removed = true;
        }

        atlasToRelease?.ReleaseIfOwned();
        return removed;
    }

    /// <summary>
    /// Evicts all registered and lazy font faces and disposes all cache-owned GPU font atlases.
    /// </summary>
    public void Clear()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        List<CachedFontAtlas>? atlasesToRelease = null;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            cacheVersion++;

            if (faces.Count > 0)
            {
                atlasesToRelease = collectAtlasesLocked();
                faces.Clear();
            }

            lazyBuiltIns.Clear();
        }

        if (atlasesToRelease is not null)
            releaseAtlases(atlasesToRelease);
    }

    /// <inheritdoc />
    public IFontAtlas? GetAtlas(FontUsage font)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var currentDefault = DefaultFamily;
        var primaryFamily = resolveFamilyAlias(font.Family, currentDefault);
        var normalizedWeight = normalizeWeight(font.Weight);

        var primary = resolveAtlasForFamily(primaryFamily, normalizedWeight, font.Italic);

        if (primary is not null)
            return primary;

        var fallbackCount = getFallbackCount();

        for (var i = 0; i < fallbackCount; i++)
        {
            if (!tryGetFallbackAt(i, out var fbKey))
                break;

            var fbFamily = resolveFamilyAlias(fbKey.Family, currentDefault);
            var fbAtlas = resolveAtlasForFamily(fbFamily, fbKey.Weight, fbKey.Italic);

            if (fbAtlas is not null)
                return fbAtlas;
        }

        if (!string.Equals(primaryFamily, currentDefault, StringComparison.OrdinalIgnoreCase))
            return resolveAtlasForFamily(currentDefault, normalizedWeight, font.Italic);

        return null;
    }

    /// <inheritdoc />
    public bool TryGetGlyph(FontUsage font, Rune codepoint, out ResolvedGlyph glyph)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var currentDefault = DefaultFamily;
        var primaryFamily = resolveFamilyAlias(font.Family, currentDefault);
        var normalizedWeight = normalizeWeight(font.Weight);

        // Pass 1: Search for the actual codepoint in primary -> fallback chain -> default family.
        var primaryAtlas = resolveAtlasForFamily(primaryFamily, normalizedWeight, font.Italic);

        if (primaryAtlas is not null && primaryAtlas.TryGetGlyph(codepoint, font.Size, out glyph))
            return true;

        var fallbackCount = getFallbackCount();

        for (var i = 0; i < fallbackCount; i++)
        {
            if (!tryGetFallbackAt(i, out var fbKey))
                break;

            var fbFamily = resolveFamilyAlias(fbKey.Family, currentDefault);
            var fbAtlas = resolveAtlasForFamily(fbFamily, fbKey.Weight, fbKey.Italic);

            if (fbAtlas is null || ReferenceEquals(fbAtlas, primaryAtlas))
                continue;

            if (fbAtlas.TryGetGlyph(codepoint, font.Size, out glyph))
                return true;
        }

        CachedFontAtlas? defaultAtlas = null;

        if (!string.Equals(primaryFamily, currentDefault, StringComparison.OrdinalIgnoreCase))
        {
            defaultAtlas = resolveAtlasForFamily(currentDefault, normalizedWeight, font.Italic);

            if (defaultAtlas is not null
                && !ReferenceEquals(defaultAtlas, primaryAtlas)
                && defaultAtlas.TryGetGlyph(codepoint, font.Size, out glyph))
            {
                return true;
            }
        }

        // Pass 2: Fall back to .notdef / U+FFFD from the first available atlas in resolution order.
        if (primaryAtlas is not null && primaryAtlas.TryGetFallbackGlyph(font.Size, out glyph))
            return true;

        for (var i = 0; i < fallbackCount; i++)
        {
            if (!tryGetFallbackAt(i, out var fbKey))
                break;

            var fbFamily = resolveFamilyAlias(fbKey.Family, currentDefault);
            var fbAtlas = resolveAtlasForFamily(fbFamily, fbKey.Weight, fbKey.Italic);

            if (fbAtlas is null || ReferenceEquals(fbAtlas, primaryAtlas))
                continue;

            if (fbAtlas.TryGetFallbackGlyph(font.Size, out glyph))
                return true;
        }

        if (defaultAtlas is not null
            && !ReferenceEquals(defaultAtlas, primaryAtlas)
            && defaultAtlas.TryGetFallbackGlyph(font.Size, out glyph))
        {
            return true;
        }

        glyph = default;
        return false;
    }

    /// <inheritdoc />
    public float GetKerning(FontUsage font, Rune left, Rune right)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var atlas = GetAtlas(font);
        return atlas?.GetKerning(left, right) ?? 0f;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        List<CachedFontAtlas>? atlasesToRelease = null;

        lock (cacheLock)
        {
            cacheVersion++;

            if (faces.Count > 0)
            {
                atlasesToRelease = collectAtlasesLocked();
                faces.Clear();
            }

            lazyBuiltIns.Clear();
            inFlight.Clear();
            fallbacks.Clear();
        }

        if (atlasesToRelease is not null)
            releaseAtlases(atlasesToRelease);
    }

    private CachedFontAtlas? resolveAtlasForFamily(string family, string normalizedWeight, bool italic)
    {
        // 1. Exact (Family, Weight, Italic)
        var exact = tryResolveExactFace(new FontFaceKey(family, normalizedWeight, italic));

        if (exact is not null)
            return exact;

        // 2. Drop Italic, keep Weight: (Family, Weight, false)
        if (italic)
        {
            var nonItalic = tryResolveExactFace(new FontFaceKey(family, normalizedWeight, false));

            if (nonItalic is not null)
                return nonItalic;
        }

        // 3. Regular upright fallback: (Family, "Regular", false)
        if (italic || !string.Equals(normalizedWeight, regular_weight, StringComparison.OrdinalIgnoreCase))
            return tryResolveExactFace(new FontFaceKey(family, regular_weight, false));

        return null;
    }

    private CachedFontAtlas? tryResolveExactFace(FontFaceKey key)
    {
        string? lazyResourceName;
        TaskCompletionSource? gateToWait = null;
        TaskCompletionSource? ownedGate = null;
        long expectedVersion = 0;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (faces.TryGetValue(key, out var loaded))
                return loaded.Atlas;

            if (!lazyBuiltIns.TryGetValue(key, out lazyResourceName))
                return null;

            if (inFlightLazy.TryGetValue(key, out var existingGate))
            {
                gateToWait = existingGate;
            }
            else
            {
                ownedGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                inFlightLazy[key] = ownedGate;
                expectedVersion = cacheVersion;
            }
        }

        if (gateToWait is not null)
        {
            gateToWait.Task.GetAwaiter().GetResult();

            lock (cacheLock)
            {
                if (Volatile.Read(ref disposed) != 0)
                    return null;

                return faces.TryGetValue(key, out var loaded) ? loaded.Atlas : null;
            }
        }

        try
        {
            var materialized = MsdfFontAtlas.TryLoad(renderer, BuiltInInterFonts.RESOURCES, lazyResourceName!, logger);

            if (materialized is null)
            {
                lock (cacheLock)
                    lazyBuiltIns.Remove(key);

                return null;
            }

            var source = new LoadSourceDescriptor(FontLoadKind.BuiltInMsdf, lazyResourceName!, 0, 0, 0);
            return commitLoadedAtlas(key, materialized, in source, expectedVersion);
        }
        finally
        {
            lock (cacheLock)
            {
                if (inFlightLazy.TryGetValue(key, out var current) && ReferenceEquals(current, ownedGate))
                    inFlightLazy.Remove(key);
            }

            ownedGate!.TrySetResult();
        }
    }

    private Task<IFontAtlas?> loadSharedAsync(
        string family,
        string? weight,
        bool italic,
        in LoadSourceDescriptor source,
        CancellationToken cancellationToken)
    {
        Task<IFontAtlas?> sharedTask;
        TaskCompletionSource<IFontAtlas?>? ownerTcs = null;
        InFlightLoadKey flightKey;
        long expectedVersion = 0;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var key = new FontFaceKey(resolveFamilyAliasLocked(family), normalizeWeight(weight), italic);

            if (faces.TryGetValue(key, out var existing) && existing.Source.Equals(source))
                return Task.FromResult<IFontAtlas?>(existing.Atlas);

            flightKey = new InFlightLoadKey(key, source);

            if (inFlight.TryGetValue(flightKey, out var existingTask))
            {
                sharedTask = existingTask;
            }
            else
            {
                ownerTcs = new TaskCompletionSource<IFontAtlas?>(TaskCreationOptions.RunContinuationsAsynchronously);
                sharedTask = ownerTcs.Task;
                inFlight[flightKey] = sharedTask;
                expectedVersion = cacheVersion;
            }
        }

        if (ownerTcs is not null)
            _ = executeSharedLoadAsync(flightKey, ownerTcs, expectedVersion);

        return cancellationToken.CanBeCanceled ? sharedTask.WaitAsync(cancellationToken) : sharedTask;
    }

    private async Task executeSharedLoadAsync(
        InFlightLoadKey flightKey,
        TaskCompletionSource<IFontAtlas?> tcs,
        long expectedVersion)
    {
        try
        {
            IFontAtlas? loaded;

            if (flightKey.Source.Kind == FontLoadKind.Msdf)
            {
                loaded = await MsdfFontAtlas.TryLoadAsync(
                    renderer,
                    resources,
                    flightKey.Source.Path,
                    logger,
                    CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                loaded = await RasterizedFontAtlas.TryLoadAsync(
                    renderer,
                    resources,
                    flightKey.Source.Path,
                    flightKey.Source.PageWidth,
                    flightKey.Source.PageHeight,
                    flightKey.Source.Padding,
                    logger,
                    CancellationToken.None).ConfigureAwait(false);
            }

            if (loaded is null)
            {
                tcs.TrySetResult(null);
                return;
            }

            var committed = commitLoadedAtlas(flightKey.FaceKey, loaded, flightKey.Source, expectedVersion);
            tcs.TrySetResult(committed);
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
        }
        finally
        {
            lock (cacheLock)
            {
                if (inFlight.TryGetValue(flightKey, out var current) && ReferenceEquals(current, tcs.Task))
                    inFlight.Remove(flightKey);
            }
        }
    }

    private CachedFontAtlas? commitLoadedAtlas(
        FontFaceKey key,
        IFontAtlas rawAtlas,
        in LoadSourceDescriptor source,
        long expectedVersion)
    {
        CachedFontAtlas wrapped;
        CachedFontAtlas? replaced = null;

        lock (cacheLock)
        {
            if (Volatile.Read(ref disposed) != 0 || cacheVersion != expectedVersion)
            {
                rawAtlas.Dispose();
                return null;
            }

            if (faces.TryGetValue(key, out var existing))
            {
                if (existing.Source.Equals(source))
                {
                    rawAtlas.Dispose();
                    return existing.Atlas;
                }

                replaced = existing.Atlas;
            }

            wrapped = new CachedFontAtlas(rawAtlas, ownsUnderlying: true);
            lazyBuiltIns.Remove(key);
            faces[key] = new CacheEntry(wrapped, source);
        }

        replaced?.ReleaseIfOwned();
        return wrapped;
    }

    private int getFallbackCount()
    {
        lock (cacheLock)
            return fallbacks.Count;
    }

    private bool tryGetFallbackAt(int index, out FontFaceKey key)
    {
        lock (cacheLock)
        {
            if ((uint)index < (uint)fallbacks.Count)
            {
                key = fallbacks[index];
                return true;
            }
        }

        key = default;
        return false;
    }

    private List<CachedFontAtlas> collectAtlasesLocked()
    {
        var list = new List<CachedFontAtlas>(faces.Count);

        foreach (var pair in faces)
            list.Add(pair.Value.Atlas);

        return list;
    }

    private static void releaseAtlases(List<CachedFontAtlas> atlases)
    {
        for (var i = 0; i < atlases.Count; i++)
            atlases[i].ReleaseIfOwned();
    }

    private string resolveFamilyAliasLocked(string family)
    {
        var trimmed = family.Trim();
        return string.Equals(trimmed, default_family_alias, StringComparison.OrdinalIgnoreCase)
            ? defaultFamily
            : trimmed;
    }

    private static string resolveFamilyAlias(string family, string currentDefault)
    {
        var trimmed = family.Trim();
        return string.Equals(trimmed, default_family_alias, StringComparison.OrdinalIgnoreCase)
            ? currentDefault
            : trimmed;
    }

    private static FontFaceKey createFaceKey(string family, string? weight, bool italic)
        => new(family.Trim(), normalizeWeight(weight), italic);

    private static string normalizeWeight(string? weight)
        => string.IsNullOrWhiteSpace(weight) ? regular_weight : weight.Trim();

    private static string? normalizeMsdfBasePath(string basePath)
    {
        var normalized = ResourcePath.TryNormalize(basePath, nameof(basePath));

        if (normalized is null)
            return null;

        string stem;

        if (normalized.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            stem = normalized[..^5];
        else if (normalized.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            stem = normalized[..^4];
        else
            stem = normalized;

        return stem.Length == 0 || stem[^1] == '/' ? null : stem;
    }

    private enum FontLoadKind
    {
        None = 0,
        Msdf = 1,
        TrueType = 2,
        BuiltInMsdf = 3,
    }

    private readonly struct FontFaceKey : IEquatable<FontFaceKey>
    {
        public FontFaceKey(string family, string weight, bool italic)
        {
            Family = family;
            Weight = weight;
            Italic = italic;
        }

        public string Family { get; }

        public string Weight { get; }

        public bool Italic { get; }

        public bool Equals(FontFaceKey other)
            => string.Equals(Family, other.Family, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Weight, other.Weight, StringComparison.OrdinalIgnoreCase)
                && Italic == other.Italic;

        public override bool Equals(object? obj) => obj is FontFaceKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Family, StringComparer.OrdinalIgnoreCase);
            hash.Add(Weight, StringComparer.OrdinalIgnoreCase);
            hash.Add(Italic);
            return hash.ToHashCode();
        }
    }

    private readonly struct LoadSourceDescriptor : IEquatable<LoadSourceDescriptor>
    {
        public LoadSourceDescriptor(FontLoadKind kind, string path, int pageWidth, int pageHeight, int padding)
        {
            Kind = kind;
            Path = path;
            PageWidth = pageWidth;
            PageHeight = pageHeight;
            Padding = padding;
        }

        public FontLoadKind Kind { get; }

        public string Path { get; }

        public int PageWidth { get; }

        public int PageHeight { get; }

        public int Padding { get; }

        public bool Equals(LoadSourceDescriptor other)
            => Kind == other.Kind
                && string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase)
                && PageWidth == other.PageWidth
                && PageHeight == other.PageHeight
                && Padding == other.Padding;

        public override bool Equals(object? obj) => obj is LoadSourceDescriptor other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Kind);
            hash.Add(Path ?? string.Empty, StringComparer.OrdinalIgnoreCase);
            hash.Add(PageWidth);
            hash.Add(PageHeight);
            hash.Add(Padding);
            return hash.ToHashCode();
        }
    }

    private readonly struct InFlightLoadKey : IEquatable<InFlightLoadKey>
    {
        public InFlightLoadKey(FontFaceKey faceKey, LoadSourceDescriptor source)
        {
            FaceKey = faceKey;
            Source = source;
        }

        public FontFaceKey FaceKey { get; }

        public LoadSourceDescriptor Source { get; }

        public bool Equals(InFlightLoadKey other)
            => FaceKey.Equals(other.FaceKey) && Source.Equals(other.Source);

        public override bool Equals(object? obj) => obj is InFlightLoadKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(FaceKey, Source);
    }

    private readonly struct CacheEntry
    {
        public CacheEntry(CachedFontAtlas atlas, LoadSourceDescriptor source)
        {
            Atlas = atlas;
            Source = source;
        }

        public CachedFontAtlas Atlas { get; }

        public LoadSourceDescriptor Source { get; }
    }
}
