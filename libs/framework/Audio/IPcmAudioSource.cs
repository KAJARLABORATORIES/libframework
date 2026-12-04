namespace kajarlabs.Framework.Audio;

/// <summary>
/// Provides pull-based interleaved 32-bit floating-point PCM audio frames for procedural synthesizers,
/// external chip emulators (such as SPC700), and custom audio decoders.
/// </summary>
/// <remarks>
/// <see cref="ReadFrames"/> may be invoked directly from the real-time native audio mixing thread.
/// Implementations must be non-blocking, lock-free, and zero-allocation inside <see cref="ReadFrames"/>.
/// </remarks>
public interface IPcmAudioSource : IDisposable
{
    /// <summary>
    /// Gets the native sample rate of this audio source in Hz (for example, <c>32000</c> or <c>48000</c>).
    /// The audio backend automatically resamples to the output device rate when necessary.
    /// </summary>
    int SampleRate { get; }

    /// <summary>
    /// Gets the number of interleaved audio channels (<c>1</c> for mono or <c>2</c> for stereo).
    /// </summary>
    int ChannelCount { get; }

    /// <summary>
    /// Gets a value indicating whether this source supports seeking via <see cref="Seek"/>.
    /// </summary>
    bool CanSeek { get; }

    /// <summary>
    /// Gets the total length of this source in PCM frames at <see cref="SampleRate"/>,
    /// or <c>-1</c> for unbounded or live-synthesized streams.
    /// </summary>
    long LengthInFrames { get; }

    /// <summary>
    /// Writes up to <c><paramref name="destination"/>.Length / <see cref="ChannelCount"/></c> interleaved
    /// float32 PCM frames in the nominal range <c>[-1.0, 1.0]</c> into <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">The interleaved float32 output buffer.</param>
    /// <returns>
    /// The number of PCM frames written. Returning fewer frames than requested (including <c>0</c>) signals end-of-stream.
    /// </returns>
    int ReadFrames(Span<float> destination);

    /// <summary>
    /// Seeks the source to the specified PCM frame index at <see cref="SampleRate"/>.
    /// </summary>
    /// <param name="frameIndex">The zero-based target frame index.</param>
    /// <returns><see langword="true"/> if seeking succeeded; otherwise, <see langword="false"/>.</returns>
    bool Seek(long frameIndex);
}
