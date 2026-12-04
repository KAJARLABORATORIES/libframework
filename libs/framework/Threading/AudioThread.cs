using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Threading;

/// <summary>
/// The game thread responsible for audio control-plane updates, command draining, and device lifecycle management.
/// </summary>
public class AudioThread : GameThread
{
    /// <summary>
    /// The default target frequency in Hz for the audio thread.
    /// </summary>
    public const double DEFAULT_FREQUENCY = 100.0;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioThread"/> class.
    /// </summary>
    /// <param name="targetFrequency">The target frequency in Hz, or <c>0</c> for uncapped execution.</param>
    /// <param name="onNewFrame">An optional callback invoked on each frame.</param>
    /// <param name="sourceClock">An optional underlying clock source.</param>
    public AudioThread(
        double targetFrequency = DEFAULT_FREQUENCY,
        Action<IFrameBasedClock>? onNewFrame = null,
        IClock? sourceClock = null)
        : base("Audio", targetFrequency, onNewFrame, sourceClock)
    {
    }
}
