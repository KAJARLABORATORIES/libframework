using kajarlabs.Framework.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// Coordinates audio backend lifecycle, control-plane updates on the <see cref="AudioThread"/>,
/// and device state for a <see cref="Platform.GameHost"/>.
/// </summary>
public sealed partial class AudioManager : IDisposable
{
    private readonly Lock lifecycleLock = new();
    private readonly IAudioBackend? preferredBackend;
    private readonly NullAudioBackend nullBackend = new();
    private readonly ILogger logger;

    private IAudioBackend activeBackend;
    private AudioDeviceInfo deviceInfo;
    private bool isInitialized;
    private bool isUsingNullBackend = true;
    private bool disposed;

    internal AudioManager(AudioThread audioThread, IAudioBackend? preferredBackend = null, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(audioThread);

        Thread = audioThread;
        this.preferredBackend = preferredBackend;
        this.logger = logger ?? NullLogger.Instance;
        activeBackend = nullBackend;
        deviceInfo = nullBackend.GetDeviceInfo();
    }

    /// <summary>
    /// Gets the dedicated <see cref="AudioThread"/> driving audio control-plane updates.
    /// </summary>
    public AudioThread Thread { get; }

    /// <summary>
    /// Gets a value indicating whether the active audio backend is currently initialized.
    /// </summary>
    public bool IsInitialized => Volatile.Read(ref isInitialized);

    /// <summary>
    /// Gets a value indicating whether audio playback is currently routed to the silent headless null backend.
    /// </summary>
    public bool IsUsingNullBackend => Volatile.Read(ref isUsingNullBackend);

    /// <summary>
    /// Gets the output sample rate in Hz reported by the active audio device.
    /// </summary>
    public int DeviceSampleRate
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.SampleRate;
        }
    }

    /// <summary>
    /// Gets the output channel count reported by the active audio device.
    /// </summary>
    public int DeviceChannels
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.Channels;
        }
    }

    /// <summary>
    /// Gets the nominal device period size in PCM frames reported by the active audio device.
    /// </summary>
    public int DevicePeriodFrames
    {
        get
        {
            lock (lifecycleLock)
                return deviceInfo.PeriodFrames;
        }
    }

    internal IAudioBackend ActiveBackend => Volatile.Read(ref activeBackend);

    /// <inheritdoc />
    public void Dispose()
    {
        IAudioBackend? backendToDispose;

        lock (lifecycleLock)
        {
            if (disposed)
                return;

            disposed = true;
            shutdownLocked();
            backendToDispose = preferredBackend;
        }

        try
        {
            backendToDispose?.Dispose();
        }
        finally
        {
            nullBackend.Dispose();
        }
    }

    internal void Initialize(bool enableHardwareAudio)
    {
        lock (lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (isInitialized)
                return;

            IAudioBackend selected = nullBackend;
            var usingNull = true;

            if (enableHardwareAudio && preferredBackend is not null)
            {
                try
                {
                    if (preferredBackend.Initialize())
                    {
                        selected = preferredBackend;
                        usingNull = false;
                    }
                    else
                    {
                        logBackendInitReturnedFalse(logger);
                    }
                }
                catch (Exception ex)
                {
                    logBackendInitFailed(logger, ex);
                }
            }

            if (usingNull)
            {
                nullBackend.Initialize();
                selected = nullBackend;
            }

            Volatile.Write(ref activeBackend, selected);
            deviceInfo = selected.GetDeviceInfo();
            Volatile.Write(ref isUsingNullBackend, usingNull);
            Volatile.Write(ref isInitialized, true);

            if (usingNull)
                logNullAudioInitialized(logger, deviceInfo.SampleRate, deviceInfo.Channels);
            else
                logAudioInitialized(logger, deviceInfo.SampleRate, deviceInfo.Channels, deviceInfo.PeriodFrames);
        }
    }

    internal void Update(double elapsedMilliseconds)
    {
        if (!Volatile.Read(ref isInitialized))
            return;

        Volatile.Read(ref activeBackend).Update(elapsedMilliseconds);
    }

    internal void Shutdown()
    {
        lock (lifecycleLock)
            shutdownLocked();
    }

    private void shutdownLocked()
    {
        if (!isInitialized)
            return;

        var current = activeBackend;

        try
        {
            current.Shutdown();
        }
        catch (Exception ex)
        {
            logBackendShutdownFailed(logger, ex);
        }
        finally
        {
            Volatile.Write(ref activeBackend, nullBackend);
            deviceInfo = nullBackend.GetDeviceInfo();
            Volatile.Write(ref isUsingNullBackend, true);
            Volatile.Write(ref isInitialized, false);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Audio initialized ({SampleRate} Hz, {Channels} ch, period {PeriodFrames} frames)")]
    private static partial void logAudioInitialized(ILogger logger, int sampleRate, int channels, int periodFrames);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Audio initialized using NullAudioBackend ({SampleRate} Hz, {Channels} ch)")]
    private static partial void logNullAudioInitialized(ILogger logger, int sampleRate, int channels);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio backend initialization returned false; falling back to NullAudioBackend")]
    private static partial void logBackendInitReturnedFalse(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Audio backend initialization failed; falling back to NullAudioBackend")]
    private static partial void logBackendInitFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error shutting down audio backend")]
    private static partial void logBackendShutdownFailed(ILogger logger, Exception exception);
}
