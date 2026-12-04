using System.Collections.Concurrent;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Tests.TestUtilities;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Tests.Audio;

public sealed partial class AudioManagerHostIntegrationTests
{
    [Fact]
    public void HeadlessGameHostUsesNullAudioBackendAndUnthrottlesAudioThread()
    {
        using var host = new HeadlessGameHost();
        using var game = new AudioDiProbeGame();

        Assert.Equal(0.0, host.Threads.Audio.TargetFrequency);
        Assert.Same(host.Threads.Audio, host.Audio.Thread);

        host.RunFrames(game, 3);

        Assert.Same(host.Audio, game.AudioAtLoad);
        Assert.Same(host.Audio, game.ResolvedAudioManager);
        Assert.Same(host.Audio, game.ChildDrawable.ResolvedAudioManager);
        Assert.True(game.AudioWasInitializedAtLoad);
        Assert.True(game.AudioUsedNullBackendAtLoad);
        Assert.False(host.Audio.IsInitialized);
    }

    [Fact]
    public void HeadlessGameHostSkipsPreferredHardwareBackend()
    {
        using var fakeBackend = new RecordingAudioBackend();
        using var host = new HeadlessGameHost(
            options: new HostOptions
            {
                UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-audio-headless-{Guid.NewGuid():N}"),
                EnableConsoleLogging = false,
                EnableFileLogging = false,
            },
            ownsUserDataPath: true,
            useRealTimeThrottling: false,
            backend: SdlPlatformBackend.INSTANCE,
            audioBackend: fakeBackend);
        using var game = new AudioDiProbeGame();

        host.RunFrames(game, 2);

        Assert.Equal(0, fakeBackend.InitializeCount);
        Assert.True(game.AudioUsedNullBackendAtLoad);
    }

    [Fact]
    public void HardwareEnabledHostInitializesAudioOnAudioThreadBeforeGameLoadAndShutsDownAfterUpdate()
    {
        var timeline = new ConcurrentQueue<string>();
        using var fakeBackend = new RecordingAudioBackend(timeline);
        using var host = new AudioEnabledHeadlessHost(fakeBackend);
        using var game = new LifecycleOrderingGame(timeline);

        host.RunFrames(game, 3);

        Assert.Equal(1, fakeBackend.InitializeCount);
        Assert.Equal(1, fakeBackend.ShutdownCount);
        Assert.Equal(host.Threads.Audio.ManagedThread?.ManagedThreadId ?? fakeBackend.InitializeThreadId, fakeBackend.InitializeThreadId);
        Assert.Equal(fakeBackend.InitializeThreadId, fakeBackend.ShutdownThreadId);
        Assert.NotEqual(fakeBackend.InitializeThreadId, game.LoadThreadId);
        Assert.False(game.UsedNullBackendDuringLoad);
        Assert.Equal(44_100, game.ObservedSampleRateDuringLoad);
        Assert.Equal(2, game.ObservedChannelsDuringLoad);
        Assert.Equal(256, game.ObservedPeriodFramesDuringLoad);

        var events = timeline.ToArray();
        var initIndex = Array.IndexOf(events, "Audio:Initialize");
        var loadIndex = Array.IndexOf(events, "Game:Load");
        var lastUpdateIndex = Array.LastIndexOf(events, "Game:Update");
        var shutdownIndex = Array.IndexOf(events, "Audio:Shutdown");

        Assert.True(initIndex >= 0 && loadIndex > initIndex, $"Expected Audio:Initialize before Game:Load. Events: [{string.Join(", ", events)}]");
        Assert.True(lastUpdateIndex >= loadIndex && shutdownIndex > lastUpdateIndex, $"Expected Audio:Shutdown after last Game:Update. Events: [{string.Join(", ", events)}]");
    }

    [Fact]
    public void FallsBackToNullAudioBackendWhenPreferredBackendReturnsFalse()
    {
        using var failingBackend = new RecordingAudioBackend(initializeResult: false);
        using var host = new AudioEnabledHeadlessHost(failingBackend);
        using var loggerProvider = new CapturingLoggerProvider();
        host.LoggerFactory.AddProvider(loggerProvider);
        using var game = new AudioDiProbeGame();

        host.RunFrames(game, 2);

        Assert.Equal(1, failingBackend.InitializeCount);
        Assert.Equal(0, failingBackend.ShutdownCount);
        Assert.True(game.AudioWasInitializedAtLoad);
        Assert.True(game.AudioUsedNullBackendAtLoad);
        Assert.Contains(
            loggerProvider.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("falling back to NullAudioBackend", StringComparison.Ordinal));
    }

    [Fact]
    public void FallsBackToNullAudioBackendWhenPreferredBackendThrows()
    {
        using var throwingBackend = new RecordingAudioBackend(throwOnInitialize: true);
        using var host = new AudioEnabledHeadlessHost(throwingBackend);
        using var loggerProvider = new CapturingLoggerProvider();
        host.LoggerFactory.AddProvider(loggerProvider);
        using var game = new AudioDiProbeGame();

        host.RunFrames(game, 2);

        Assert.Equal(1, throwingBackend.InitializeCount);
        Assert.True(game.AudioWasInitializedAtLoad);
        Assert.True(game.AudioUsedNullBackendAtLoad);
        Assert.Contains(
            loggerProvider.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("falling back to NullAudioBackend", StringComparison.Ordinal));
    }

    private sealed class AudioEnabledHeadlessHost : HeadlessGameHost
    {
        public AudioEnabledHeadlessHost(IAudioBackend audioBackend)
            : base(
                options: new HostOptions
                {
                    UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-audio-host-{Guid.NewGuid():N}"),
                    EnableConsoleLogging = false,
                    EnableFileLogging = false,
                },
                ownsUserDataPath: true,
                useRealTimeThrottling: false,
                backend: SdlPlatformBackend.INSTANCE,
                audioBackend: audioBackend)
        {
        }

        protected override bool ShouldEnableAudio => true;
    }

    private sealed partial class AudioDiProbeGame : Game
    {
        [Resolved]
        public AudioManager ResolvedAudioManager { get; private set; } = null!;

        public AudioDiProbeDrawable ChildDrawable { get; } = new();

        public AudioManager? AudioAtLoad { get; private set; }

        public bool AudioWasInitializedAtLoad { get; private set; }

        public bool AudioUsedNullBackendAtLoad { get; private set; }

        public AudioDiProbeGame()
        {
            Root.Add(ChildDrawable);
        }

        protected override void Load()
        {
            AudioAtLoad = Audio;
            AudioWasInitializedAtLoad = Audio.IsInitialized;
            AudioUsedNullBackendAtLoad = Audio.IsUsingNullBackend;
        }
    }

    private sealed partial class AudioDiProbeDrawable : Drawable
    {
        [Resolved]
        public AudioManager ResolvedAudioManager { get; private set; } = null!;
    }

    private sealed class LifecycleOrderingGame : Game
    {
        private readonly ConcurrentQueue<string> timeline;

        public LifecycleOrderingGame(ConcurrentQueue<string> timeline)
        {
            this.timeline = timeline;
        }

        public int LoadThreadId { get; private set; } = -1;

        public bool UsedNullBackendDuringLoad { get; private set; }

        public int ObservedSampleRateDuringLoad { get; private set; }

        public int ObservedChannelsDuringLoad { get; private set; }

        public int ObservedPeriodFramesDuringLoad { get; private set; }

        protected override void Load()
        {
            LoadThreadId = Environment.CurrentManagedThreadId;
            UsedNullBackendDuringLoad = Audio.IsUsingNullBackend;
            ObservedSampleRateDuringLoad = Audio.DeviceSampleRate;
            ObservedChannelsDuringLoad = Audio.DeviceChannels;
            ObservedPeriodFramesDuringLoad = Audio.DevicePeriodFrames;
            timeline.Enqueue("Game:Load");
        }

        protected override void Update()
        {
            timeline.Enqueue("Game:Update");
        }
    }

    private sealed class RecordingAudioBackend : IAudioBackend
    {
        private readonly ConcurrentQueue<string>? timeline;
        private readonly bool initializeResult;
        private readonly bool throwOnInitialize;

        private int initializeCount;
        private int shutdownCount;
        private int initializeThreadId = -1;
        private int shutdownThreadId = -1;
        private bool initialized;

        public RecordingAudioBackend(
            ConcurrentQueue<string>? timeline = null,
            bool initializeResult = true,
            bool throwOnInitialize = false)
        {
            this.timeline = timeline;
            this.initializeResult = initializeResult;
            this.throwOnInitialize = throwOnInitialize;
        }

        public int InitializeCount => Volatile.Read(ref initializeCount);

        public int ShutdownCount => Volatile.Read(ref shutdownCount);

        public int InitializeThreadId => Volatile.Read(ref initializeThreadId);

        public int ShutdownThreadId => Volatile.Read(ref shutdownThreadId);

        public bool IsInitialized => Volatile.Read(ref initialized);

        public bool Initialize()
        {
            Interlocked.Increment(ref initializeCount);
            Volatile.Write(ref initializeThreadId, Environment.CurrentManagedThreadId);

            if (throwOnInitialize)
                throw new InvalidOperationException("Simulated audio hardware failure.");

            if (!initializeResult)
                return false;

            Volatile.Write(ref initialized, true);
            timeline?.Enqueue("Audio:Initialize");
            return true;
        }

        public void Shutdown()
        {
            if (!Volatile.Read(ref initialized))
                return;

            Volatile.Write(ref initialized, false);
            Interlocked.Increment(ref shutdownCount);
            Volatile.Write(ref shutdownThreadId, Environment.CurrentManagedThreadId);
            timeline?.Enqueue("Audio:Shutdown");
        }

        public void Update(double elapsedMilliseconds)
        {
        }

        public AudioDeviceInfo GetDeviceInfo() => new(44_100, 2, 256);

        public AudioBusHandle CreateBus(AudioBusHandle parentBus) => AudioBusHandle.Invalid;

        public void DestroyBus(AudioBusHandle bus)
        {
        }

        public void SetBusVolume(AudioBusHandle bus, float volume)
        {
        }

        public void SetBusPan(AudioBusHandle bus, float pan)
        {
        }

        public void SetBusPitch(AudioBusHandle bus, float pitch)
        {
        }

        public AudioTrackHandle CreateTrackFromMemory(AudioBusHandle bus, ReadOnlySpan<byte> encodedData) => AudioTrackHandle.Invalid;

        public AudioTrackHandle CreateTrackFromPcmSource(AudioBusHandle bus, IPcmAudioSource source) => AudioTrackHandle.Invalid;

        public void DestroyTrack(AudioTrackHandle track)
        {
        }

        public void StartTrack(AudioTrackHandle track)
        {
        }

        public void StopTrack(AudioTrackHandle track)
        {
        }

        public bool SeekTrackPcm(AudioTrackHandle track, long frameIndex) => false;

        public AudioTrackCursorState GetTrackCursorState(AudioTrackHandle track) => default;

        public void SetTrackLooping(AudioTrackHandle track, bool looping)
        {
        }

        public void SetTrackVolume(AudioTrackHandle track, float volume)
        {
        }

        public void SetTrackPan(AudioTrackHandle track, float pan)
        {
        }

        public void SetTrackPitch(AudioTrackHandle track, float pitch)
        {
        }

        public AudioSampleHandle CreateSampleFromMemory(ReadOnlySpan<byte> encodedData) => AudioSampleHandle.Invalid;

        public void DestroySample(AudioSampleHandle sample)
        {
        }

        public AudioChannelHandle PlaySample(AudioSampleHandle sample, AudioBusHandle bus, float volume, float pan, float pitch) => AudioChannelHandle.Invalid;

        public void DestroyChannel(AudioChannelHandle channel)
        {
        }

        public void StopChannel(AudioChannelHandle channel)
        {
        }

        public bool IsChannelPlaying(AudioChannelHandle channel) => false;

        public void SetChannelVolume(AudioChannelHandle channel, float volume)
        {
        }

        public void SetChannelPan(AudioChannelHandle channel, float pan)
        {
        }

        public void SetChannelPitch(AudioChannelHandle channel, float pitch)
        {
        }

        public void Dispose() => Shutdown();
    }
}
