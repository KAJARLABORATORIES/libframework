namespace kajarlabs.Framework.Testing;

/// <summary>
/// Configuration options controlling headless <see cref="TestScene"/> execution.
/// </summary>
public sealed class HeadlessTestOptions
{
    internal static readonly HeadlessTestOptions DEFAULT = new();

    /// <summary>
    /// Gets or sets the fixed frame delta in milliseconds applied to <see cref="TestScene.SceneClock"/>
    /// during headless runs for deterministic animation and timing behavior, or <see langword="null"/>
    /// to use real-time deltas. Defaults to <c>16.0</c>.
    /// </summary>
    public double? FrameDeltaMs { get; set; } = 16.0;

    /// <summary>
    /// Gets or sets the maximum wall-clock duration in milliseconds allowed for an entire scene execution
    /// before failing with a timeout. Defaults to <c>30000</c>.
    /// </summary>
    public double SceneTimeoutMs { get; set; } = 30_000.0;

    /// <summary>
    /// Gets or sets the logical viewport width in pixels used while hosting the scene. Defaults to <c>1280</c>.
    /// </summary>
    public int ViewportWidth { get; set; } = 1280;

    /// <summary>
    /// Gets or sets the logical viewport height in pixels used while hosting the scene. Defaults to <c>720</c>.
    /// </summary>
    public int ViewportHeight { get; set; } = 720;

    internal void Validate()
    {
        if (FrameDeltaMs is { } delta && (!double.IsFinite(delta) || delta <= 0))
            throw new ArgumentOutOfRangeException(nameof(FrameDeltaMs), delta, "FrameDeltaMs must be null or a finite positive number.");

        if (!double.IsFinite(SceneTimeoutMs) || SceneTimeoutMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(SceneTimeoutMs), SceneTimeoutMs, "SceneTimeoutMs must be a finite positive number.");

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ViewportWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ViewportHeight, 0);
    }
}
