using kajarlabs.Framework.IO.Resources;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// Loads, decodes, and caches <see cref="Sample"/> sound effects from an <see cref="IResourceProvider"/>,
/// probing standard audio extensions (<c>.wav</c>, <c>.ogg</c>, <c>.mp3</c>, <c>.flac</c>), with thread-safe
/// concurrent <see cref="GetAsync"/> coalescing and shared lifetime protection.
/// </summary>
public sealed class SampleStore : ISampleStore
{
    private static readonly string[] default_extensions = [".wav", ".ogg", ".mp3", ".flac"];

    private readonly AudioManager audio;
    private readonly IResourceProvider resources;
    private readonly AudioBus? defaultBus;
    private readonly Lock cacheLock = new();
    private readonly Dictionary<string, Sample> cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Sample> ownedSamples = [];
    private readonly Dictionary<string, Task<Sample?>> inFlight = new(StringComparer.OrdinalIgnoreCase);

    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleStore"/> class.
    /// </summary>
    /// <param name="audio">The audio manager used to decode and manage sample instances.</param>
    /// <param name="resources">
    /// The resource provider queried for encoded audio bytes. This store does not take ownership of
    /// <paramref name="resources"/> and does not dispose it.
    /// </param>
    /// <param name="bus">
    /// An optional default mixer bus for loaded samples, or <see langword="null"/> to route to
    /// <see cref="AudioMixer.Samples"/>.
    /// </param>
    public SampleStore(AudioManager audio, IResourceProvider resources, AudioBus? bus = null)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(resources);

        this.audio = audio;
        this.resources = resources;
        defaultBus = bus;
    }

    /// <inheritdoc />
    public Sample? Get(string name)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var normalized = ResourcePath.TryNormalize(name);
        if (normalized is null)
            return null;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (cache.TryGetValue(normalized, out var cached) && !cached.IsDisposed)
                return cached;
        }

        var resolvedKey = resolveCandidateKey(normalized);
        if (resolvedKey is null)
            return null;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (cache.TryGetValue(resolvedKey, out var existing) && !existing.IsDisposed)
            {
                cache[normalized] = existing;
                return existing;
            }
        }

        var bytes = resources.GetBytes(resolvedKey);
        if (bytes is null || bytes.Length == 0)
            return null;

        return createAndCache(normalized, resolvedKey, bytes);
    }

    /// <inheritdoc />
    public Task<Sample?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var normalized = ResourcePath.TryNormalize(name);
        if (normalized is null)
            return Task.FromResult<Sample?>(null);

        cancellationToken.ThrowIfCancellationRequested();

        Task<Sample?> loadTask;

        lock (cacheLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (cache.TryGetValue(normalized, out var cached) && !cached.IsDisposed)
                return Task.FromResult<Sample?>(cached);

            if (!inFlight.TryGetValue(normalized, out loadTask!))
            {
                loadTask = loadAsyncCore(normalized);
                inFlight[normalized] = loadTask;
            }
        }

        return cancellationToken.CanBeCanceled ? loadTask.WaitAsync(cancellationToken) : loadTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        Sample[] toDispose;

        lock (cacheLock)
        {
            toDispose = ownedSamples.Count > 0 ? ownedSamples.ToArray() : [];
            ownedSamples.Clear();
            cache.Clear();
            inFlight.Clear();
        }

        for (var i = 0; i < toDispose.Length; i++)
            toDispose[i].DisposeInternal(notifyManager: true);
    }

    private async Task<Sample?> loadAsyncCore(string normalized)
    {
        try
        {
            var resolvedKey = resolveCandidateKey(normalized);
            if (resolvedKey is null)
                return null;

            lock (cacheLock)
            {
                if (Volatile.Read(ref disposed) != 0)
                    return null;

                if (cache.TryGetValue(resolvedKey, out var existing) && !existing.IsDisposed)
                {
                    cache[normalized] = existing;
                    return existing;
                }
            }

            var bytes = await resources.GetBytesAsync(resolvedKey).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
                return null;

            return createAndCache(normalized, resolvedKey, bytes);
        }
        finally
        {
            lock (cacheLock)
                inFlight.Remove(normalized);
        }
    }

    private Sample? createAndCache(string normalized, string resolvedKey, byte[] bytes)
    {
        if (Volatile.Read(ref disposed) != 0)
            return null;

        var created = audio.CreateSampleFromMemory(resolvedKey, bytes, defaultBus, ownedByStore: true);
        if (created is null)
            return null;

        Sample? duplicateToDispose = null;

        lock (cacheLock)
        {
            if (Volatile.Read(ref disposed) != 0)
            {
                duplicateToDispose = created;
            }
            else if (cache.TryGetValue(resolvedKey, out var existing) && !existing.IsDisposed)
            {
                cache[normalized] = existing;
                duplicateToDispose = created;
                created = existing;
            }
            else
            {
                cache[resolvedKey] = created;
                cache[normalized] = created;
                ownedSamples.Add(created);
            }
        }

        duplicateToDispose?.DisposeInternal(notifyManager: true);
        return Volatile.Read(ref disposed) != 0 ? null : created;
    }

    private string? resolveCandidateKey(string normalized)
    {
        if (resources.Exists(normalized))
            return normalized;

        if (hasKnownExtension(normalized))
            return null;

        for (var i = 0; i < default_extensions.Length; i++)
        {
            var candidate = string.Concat(normalized, default_extensions[i]);
            if (resources.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static bool hasKnownExtension(string path)
    {
        for (var i = 0; i < default_extensions.Length; i++)
        {
            if (path.EndsWith(default_extensions[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
