using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.DevTools.Snapshots;

/// <summary>
/// Immutable timing and lifecycle snapshot of a single <see cref="GameThread"/>.
/// </summary>
public sealed record ThreadStatsSnapshot(
    string Name,
    GameThreadState State,
    long FrameCount,
    double TargetFrequency,
    double ElapsedFrameTimeMs,
    double LastWorkDurationMs);

/// <summary>
/// Immutable snapshot of host threads, renderer counters, and managed memory/GC statistics.
/// </summary>
public sealed record FrameStatsSnapshot(
    DateTimeOffset CapturedAt,
    float ViewportWidth,
    float ViewportHeight,
    int LastFrameDrawCallCount,
    int LastFrameQuadCount,
    long ManagedHeapBytes,
    long TotalAllocatedBytes,
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections,
    ThreadStatsSnapshot InputThread,
    ThreadStatsSnapshot AudioThread,
    ThreadStatsSnapshot UpdateThread,
    ThreadStatsSnapshot DrawThread);
