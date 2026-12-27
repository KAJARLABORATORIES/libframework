namespace kajarlabs.Framework.DevTools.Snapshots;

/// <summary>
/// Immutable snapshot of a single <see cref="kajarlabs.Framework.Audio.AudioBus"/>.
/// </summary>
public sealed record AudioBusSnapshot(
    string Name,
    string? ParentName,
    double Volume,
    double AggregateVolume,
    double Balance,
    double AggregateBalance,
    double Frequency,
    double AggregateFrequency,
    bool IsDisposed);

/// <summary>
/// Immutable snapshot of <see cref="kajarlabs.Framework.Audio.AudioManager"/> and its <see cref="kajarlabs.Framework.Audio.AudioMixer"/> buses.
/// </summary>
public sealed record AudioStateSnapshot(
    bool IsInitialized,
    bool IsUsingNullBackend,
    int DeviceSampleRate,
    int DeviceChannels,
    int DevicePeriodFrames,
    int ActiveTrackCount,
    int ActiveSampleCount,
    IReadOnlyList<AudioBusSnapshot> Buses);
