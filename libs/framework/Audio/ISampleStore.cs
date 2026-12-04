namespace kajarlabs.Framework.Audio;

/// <summary>
/// Resolves, loads, and caches pre-decoded <see cref="Sample"/> assets from an underlying resource provider.
/// </summary>
public interface ISampleStore : IDisposable
{
    /// <summary>
    /// Synchronously retrieves a cached <see cref="Sample"/> or loads and caches it from the underlying
    /// resource provider.
    /// </summary>
    /// <param name="name">The relative resource name, with or without an audio file extension.</param>
    /// <returns>
    /// A store-owned <see cref="Sample"/> whose <see cref="IDisposable.Dispose"/> is a safe no-op, or
    /// <see langword="null"/> if the resource is missing or cannot be loaded.
    /// </returns>
    Sample? Get(string name);

    /// <summary>
    /// Asynchronously retrieves a cached <see cref="Sample"/> or loads and caches it from the underlying
    /// resource provider, coalescing concurrent loads for the same resource key.
    /// </summary>
    /// <param name="name">The relative resource name, with or without an audio file extension.</param>
    /// <param name="cancellationToken">A token that cancels waiting on the asynchronous load.</param>
    /// <returns>
    /// A store-owned <see cref="Sample"/> whose <see cref="IDisposable.Dispose"/> is a safe no-op, or
    /// <see langword="null"/> if the resource is missing or cannot be loaded.
    /// </returns>
    Task<Sample?> GetAsync(string name, CancellationToken cancellationToken = default);
}
