namespace kajarlabs.Framework.Audio;

/// <summary>
/// Resolves and loads playable <see cref="Track"/> instances from an underlying resource provider.
/// </summary>
public interface ITrackStore : IDisposable
{
    /// <summary>
    /// Synchronously resolves and creates a new playable <see cref="Track"/> for <paramref name="name"/>,
    /// or returns <see langword="null"/> if the resource is missing or cannot be loaded.
    /// </summary>
    /// <param name="name">The relative resource name, with or without an audio file extension.</param>
    /// <returns>A new caller-owned <see cref="Track"/>, or <see langword="null"/> if unavailable.</returns>
    Track? Get(string name);

    /// <summary>
    /// Asynchronously resolves and creates a new playable <see cref="Track"/> for <paramref name="name"/>,
    /// or returns <see langword="null"/> if the resource is missing or cannot be loaded.
    /// </summary>
    /// <param name="name">The relative resource name, with or without an audio file extension.</param>
    /// <param name="cancellationToken">A token that cancels the asynchronous read operation.</param>
    /// <returns>A new caller-owned <see cref="Track"/>, or <see langword="null"/> if unavailable.</returns>
    Task<Track?> GetAsync(string name, CancellationToken cancellationToken = default);
}
