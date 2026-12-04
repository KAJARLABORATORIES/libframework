using kajarlabs.Framework.IO.Resources;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// Loads playable <see cref="Track"/> instances from an <see cref="IResourceProvider"/>, probing standard audio
/// extensions (<c>.ogg</c>, <c>.mp3</c>, <c>.flac</c>, <c>.wav</c>) when no explicit extension is provided.
/// </summary>
public sealed class TrackStore : ITrackStore
{
    private static readonly string[] default_extensions = [".ogg", ".mp3", ".flac", ".wav"];

    private readonly AudioManager audio;
    private readonly IResourceProvider resources;
    private readonly AudioBus? defaultBus;
    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrackStore"/> class.
    /// </summary>
    /// <param name="audio">The audio manager used to create track instances.</param>
    /// <param name="resources">
    /// The resource provider queried for encoded audio bytes. This store does not take ownership of
    /// <paramref name="resources"/> and does not dispose it.
    /// </param>
    /// <param name="bus">
    /// An optional default mixer bus for created tracks, or <see langword="null"/> to route to
    /// <see cref="AudioMixer.Tracks"/>.
    /// </param>
    public TrackStore(AudioManager audio, IResourceProvider resources, AudioBus? bus = null)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ArgumentNullException.ThrowIfNull(resources);

        this.audio = audio;
        this.resources = resources;
        defaultBus = bus;
    }

    /// <inheritdoc />
    public Track? Get(string name)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var normalized = ResourcePath.TryNormalize(name);
        if (normalized is null)
            return null;

        if (!tryReadCandidateBytes(normalized, out var resolvedKey, out var bytes))
            return null;

        return audio.CreateTrackFromMemory(resolvedKey, bytes, defaultBus);
    }

    /// <inheritdoc />
    public async Task<Track?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var normalized = ResourcePath.TryNormalize(name);
        if (normalized is null)
            return null;

        cancellationToken.ThrowIfCancellationRequested();

        var resolvedKey = resolveCandidateKey(normalized);
        if (resolvedKey is null)
            return null;

        var bytes = await resources.GetBytesAsync(resolvedKey, cancellationToken).ConfigureAwait(false);
        if (bytes is null || bytes.Length == 0)
            return null;

        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return audio.CreateTrackFromMemory(resolvedKey, bytes, defaultBus);
    }

    /// <inheritdoc />
    public void Dispose()
        => Interlocked.Exchange(ref disposed, 1);

    private bool tryReadCandidateBytes(string normalized, out string resolvedKey, out byte[] bytes)
    {
        var candidate = resolveCandidateKey(normalized);
        if (candidate is not null)
        {
            var data = resources.GetBytes(candidate);
            if (data is { Length: > 0 })
            {
                resolvedKey = candidate;
                bytes = data;
                return true;
            }
        }

        resolvedKey = string.Empty;
        bytes = [];
        return false;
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
