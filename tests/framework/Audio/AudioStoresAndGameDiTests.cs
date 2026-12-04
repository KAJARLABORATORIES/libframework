using System.Buffers.Binary;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed partial class AudioStoresAndGameDiTests
{
    [Fact]
    public async Task TrackStoreProbesExtensionsAndReturnsIndependentTrackInstances()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var resources = new MemoryResourceProvider();
        resources.Add("theme.wav", createSilentWav(sampleRate: 24_000, channels: 2, frames: 24_000));

        using var store = manager.GetTrackStore(resources);

        using var trackA = store.Get("theme");
        using var trackB = await store.GetAsync("theme", TestContext.Current.CancellationToken);

        Assert.NotNull(trackA);
        Assert.NotNull(trackB);
        Assert.NotSame(trackA, trackB);
        Assert.Equal("theme.wav", trackA.Name);
        Assert.Equal(1_000.0, trackA.Length, precision: 6);
        Assert.Null(store.Get("missing"));
    }

    [Fact]
    public async Task SampleStoreCachesAliasesCoalescesAsyncLoadsAndProtectsLifetime()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        using var inner = new MemoryResourceProvider();
        inner.Add("confirm.wav", createSilentWav(sampleRate: 10_000, channels: 1, frames: 1_000));
        using var countingProvider = new CountingResourceProvider(inner);

        var store = manager.GetSampleStore(countingProvider);

        var tasks = new Task<Sample?>[8];
        for (var i = 0; i < tasks.Length; i++)
            tasks[i] = store.GetAsync("confirm", TestContext.Current.CancellationToken);

        var results = await Task.WhenAll(tasks);
        var first = Assert.IsType<Sample>(results[0]);

        for (var i = 1; i < results.Length; i++)
            Assert.Same(first, results[i]);

        Assert.Same(first, store.Get("confirm.wav"));
        Assert.Equal(1, countingProvider.GetBytesAsyncCalls);

        // External Dispose is ignored on store-owned samples.
        first.Dispose();
        Assert.False(first.IsDisposed);

        store.Dispose();
        Assert.True(first.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => store.Get("confirm"));
    }

    [Fact]
    public void GameScopesTracksAndSamplesNamespacesAndRegistersStoresInDi()
    {
        using var host = new HeadlessGameHost();
        using var game = new AudioStoreDiGame();

        using var memory = new MemoryResourceProvider();
        memory.Add("Tracks/bgm.wav", createSilentWav(sampleRate: 10_000, channels: 2, frames: 20_000));
        memory.Add("fallback-track.wav", createSilentWav(sampleRate: 10_000, channels: 2, frames: 5_000));
        memory.Add("Samples/click.wav", createSilentWav(sampleRate: 10_000, channels: 1, frames: 1_000));
        memory.Add("fallback-sample.wav", createSilentWav(sampleRate: 10_000, channels: 1, frames: 1_000));
        game.Resources.AddProvider(memory, leaveOpen: true);

        host.RunFrames(game, 3);

        Assert.Same(game.Tracks, game.ResolvedTrackStore);
        Assert.Same(game.Tracks, game.ResolvedConcreteTrackStore);
        Assert.Same(game.Samples, game.ResolvedSampleStore);
        Assert.Same(game.Samples, game.ResolvedConcreteSampleStore);
        Assert.Same(game.Tracks, game.Child.ResolvedTrackStore);
        Assert.Same(game.Samples, game.Child.ResolvedSampleStore);

        Assert.True(game.LoadedNamespacedTrack);
        Assert.True(game.LoadedFallbackTrack);
        Assert.True(game.LoadedNamespacedSample);
        Assert.True(game.LoadedFallbackSample);
    }

    private sealed partial class AudioStoreDiGame : Game
    {
        [Resolved]
        public ITrackStore ResolvedTrackStore { get; private set; } = null!;

        [Resolved]
        public TrackStore ResolvedConcreteTrackStore { get; private set; } = null!;

        [Resolved]
        public ISampleStore ResolvedSampleStore { get; private set; } = null!;

        [Resolved]
        public SampleStore ResolvedConcreteSampleStore { get; private set; } = null!;

        public AudioStoreProbeDrawable Child { get; } = new();

        public bool LoadedNamespacedTrack { get; private set; }

        public bool LoadedFallbackTrack { get; private set; }

        public bool LoadedNamespacedSample { get; private set; }

        public bool LoadedFallbackSample { get; private set; }

        public AudioStoreDiGame()
        {
            Root.Add(Child);
        }

        protected override void Load()
        {
            using var bgm = Tracks.Get("bgm");
            using var fallbackTrack = Tracks.Get("fallback-track");
            var click = Samples.Get("click");
            var fallbackSample = Samples.Get("fallback-sample");

            LoadedNamespacedTrack = bgm is not null && Math.Abs(bgm.Length - 2_000.0) < 0.01;
            LoadedFallbackTrack = fallbackTrack is not null && Math.Abs(fallbackTrack.Length - 500.0) < 0.01;
            LoadedNamespacedSample = click is not null;
            LoadedFallbackSample = fallbackSample is not null;
        }
    }

    private sealed partial class AudioStoreProbeDrawable : Drawable
    {
        [Resolved]
        public ITrackStore ResolvedTrackStore { get; private set; } = null!;

        [Resolved]
        public ISampleStore ResolvedSampleStore { get; private set; } = null!;
    }

    private sealed class CountingResourceProvider : IResourceProvider
    {
        private readonly IResourceProvider inner;
        private int getBytesAsyncCalls;

        public CountingResourceProvider(IResourceProvider inner)
        {
            this.inner = inner;
        }

        public int GetBytesAsyncCalls => Volatile.Read(ref getBytesAsyncCalls);

        public Stream? GetStream(string name) => inner.GetStream(name);

        public byte[]? GetBytes(string name) => inner.GetBytes(name);

        public async Task<byte[]?> GetBytesAsync(string name, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref getBytesAsyncCalls);
            await Task.Delay(15, cancellationToken).ConfigureAwait(false);
            return await inner.GetBytesAsync(name, cancellationToken).ConfigureAwait(false);
        }

        public bool Exists(string name) => inner.Exists(name);

        public IEnumerable<string> GetAvailableResources() => inner.GetAvailableResources();

        public void Dispose()
        {
        }
    }

    private static byte[] createSilentWav(int sampleRate, short channels, int frames)
    {
        const short bits_per_sample = 16;
        var blockAlign = (short)(channels * (bits_per_sample / 8));
        var byteRate = sampleRate * blockAlign;
        var dataSize = frames * blockAlign;
        var buffer = new byte[44 + dataSize];

        buffer[0] = (byte)'R';
        buffer[1] = (byte)'I';
        buffer[2] = (byte)'F';
        buffer[3] = (byte)'F';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), (uint)(36 + dataSize));
        buffer[8] = (byte)'W';
        buffer[9] = (byte)'A';
        buffer[10] = (byte)'V';
        buffer[11] = (byte)'E';

        buffer[12] = (byte)'f';
        buffer[13] = (byte)'m';
        buffer[14] = (byte)'t';
        buffer[15] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(22, 2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(24, 4), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(28, 4), (uint)byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(32, 2), (ushort)blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(34, 2), (ushort)bits_per_sample);

        buffer[36] = (byte)'d';
        buffer[37] = (byte)'a';
        buffer[38] = (byte)'t';
        buffer[39] = (byte)'a';
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(40, 4), (uint)dataSize);

        return buffer;
    }
}
