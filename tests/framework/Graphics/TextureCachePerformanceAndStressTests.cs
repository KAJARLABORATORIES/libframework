using System.Collections.Concurrent;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Graphics;

public sealed class TextureCachePerformanceAndStressTests
{
    private const string image_fixtures_prefix = "kajarlabs.Framework.Tests.Graphics.Decoding.Fixtures";
    private const string io_fixtures_prefix = "kajarlabs.Framework.Tests.IO.Resources.Fixtures";

    [Fact]
    public void ResourcePathTryNormalizeCanonicalPathsAllocatesZeroBytes()
    {
        const string flat_path = "sample-rgba.png";
        const string nested_path = "textures/ui/icons/button_hover.png";

        // Warm up JIT/tiered compilation before measuring allocations.
        for (var i = 0; i < 256; i++)
        {
            _ = ResourcePath.TryNormalize(flat_path);
            _ = ResourcePath.TryNormalize(nested_path);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 256; i++)
        {
            var flat = ResourcePath.TryNormalize(flat_path);
            var nested = ResourcePath.TryNormalize(nested_path);

            if (!ReferenceEquals(flat, flat_path) || !ReferenceEquals(nested, nested_path))
                Assert.Fail("Canonical path normalization must return the original string reference.");
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void CompositeAndAssemblyResourceProviderExistsAllocatesZeroBytes()
    {
        using var assemblyProvider = new AssemblyResourceProvider(typeof(TextureCachePerformanceAndStressTests).Assembly, io_fixtures_prefix);
        using var memoryProvider = new MemoryResourceProvider();
        memoryProvider.Add("textures/hero.png", [1, 2, 3, 4]);

        using var composite = new CompositeResourceProvider();
        composite.AddProvider(assemblyProvider, leaveOpen: true);
        composite.AddProvider(memoryProvider, leaveOpen: true);

        const string assembly_nested = "UI/button.hover.txt";
        const string memory_hit = "textures/hero.png";
        const string missing_path = "textures/does-not-exist.png";

        Assert.True(assemblyProvider.Exists(assembly_nested));
        Assert.True(composite.Exists(assembly_nested));
        Assert.True(composite.Exists(memory_hit));
        Assert.False(composite.Exists(missing_path));

        for (var i = 0; i < 256; i++)
        {
            _ = assemblyProvider.Exists(assembly_nested);
            _ = assemblyProvider.Exists(missing_path);
            _ = composite.Exists(assembly_nested);
            _ = composite.Exists(memory_hit);
            _ = composite.Exists(missing_path);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 256; i++)
        {
            if (!assemblyProvider.Exists(assembly_nested)
                || assemblyProvider.Exists(missing_path)
                || !composite.Exists(assembly_nested)
                || !composite.Exists(memory_hit)
                || composite.Exists(missing_path))
            {
                Assert.Fail("Unexpected Exists result during zero-allocation probe.");
            }
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void TextureCacheGetAndTryGetCachedHitsAllocateZeroBytes()
    {
        using var renderer = new NullRenderer(640, 480);
        using var resources = new AssemblyResourceProvider(typeof(TextureCachePerformanceAndStressTests).Assembly, image_fixtures_prefix);
        using var cache = new TextureCache(renderer, resources);

        const string alias_key = "sample-rgba";
        const string explicit_key = "sample-rgba.png";

        var expected = cache.Get(alias_key);
        Assert.NotNull(expected);
        Assert.Same(expected, cache.Get(explicit_key));

        for (var i = 0; i < 256; i++)
        {
            _ = cache.Get(alias_key);
            _ = cache.Get(explicit_key);
            _ = cache.TryGetCached(alias_key, out _);
            _ = cache.TryGetCached(explicit_key, out _);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 256; i++)
        {
            var fromAlias = cache.Get(alias_key);
            var fromExplicit = cache.Get(explicit_key);
            var foundAlias = cache.TryGetCached(alias_key, out var cachedAlias);
            var foundExplicit = cache.TryGetCached(explicit_key, out var cachedExplicit);

            if (!ReferenceEquals(fromAlias, expected)
                || !ReferenceEquals(fromExplicit, expected)
                || !foundAlias
                || !ReferenceEquals(cachedAlias, expected)
                || !foundExplicit
                || !ReferenceEquals(cachedExplicit, expected))
            {
                Assert.Fail("TextureCache warm hit returned unexpected texture reference.");
            }
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void GpuQuadBatcherDrawQuadUnwrappingCachedTextureAllocatesZeroBytes()
    {
        var backend = new ConcurrentTrackingGpuBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x5000));

        using var resources = new AssemblyResourceProvider(typeof(TextureCachePerformanceAndStressTests).Assembly, image_fixtures_prefix);
        using var cache = new TextureCache(renderer, resources);

        var cachedTexture = cache.Get("sample-rgba");
        Assert.NotNull(cachedTexture);
        Assert.IsAssignableFrom<ITextureWrapper>(cachedTexture);

        // Flush initial staged uploads and warm up GPU frame + batcher paths before measuring.
        var destination = new RectangleF(10f, 20f, 64f, 64f);
        var uv = new RectangleF(0f, 0f, 1f, 1f);

        for (var i = 0; i < 32; i++)
        {
            renderer.BeginFrame();
            renderer.DrawQuad(cachedTexture, destination, uv, Color4.WHITE);
            renderer.EndFrame();
        }

        renderer.BeginFrame();
        var batcher = renderer.QuadBatcher!;

        for (var i = 0; i < 64; i++)
            batcher.DrawQuad(cachedTexture, destination, uv, Color4.WHITE);

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 256; i++)
            batcher.DrawQuad(cachedTexture, destination, uv, Color4.WHITE);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);

        renderer.EndFrame();
    }

    [Fact]
    public async Task ConcurrentTextureCacheOperationsAndRendererFramesCleanUpAllGpuResources()
    {
        var ct = TestContext.Current.CancellationToken;
        var backend = new ConcurrentTrackingGpuBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x5100));

        using var resources = new AssemblyResourceProvider(typeof(TextureCachePerformanceAndStressTests).Assembly, image_fixtures_prefix);
        var cache = new TextureCache(renderer, resources);

        string[] keys =
        [
            "sample-rgba",
            "sample-rgba.png",
            "sample-rgb.jpg",
            "sample-rgb.bmp",
            "sample-rgba.tga",
        ];

        var exceptions = new ConcurrentQueue<Exception>();
        using var stopSignal = new CancellationTokenSource();

        // Dedicated render thread exercising BeginFrame / DrawQuad / EndFrame continuously while workers mutate cache.
        var renderTask = Task.Run(() =>
        {
            try
            {
                var iteration = 0;

                while (!stopSignal.IsCancellationRequested)
                {
                    renderer.BeginFrame();
                    renderer.DrawQuad(renderer.WhitePixel, new RectangleF(0f, 0f, 16f, 16f), Color4.WHITE);

                    if (cache.TryGetCached(keys[iteration % keys.Length], out var cached))
                    {
                        try
                        {
                            renderer.DrawQuad(cached, new RectangleF(20f, 20f, 32f, 32f), Color4.WHITE);
                        }
                        catch (ObjectDisposedException)
                        {
                            // Expected if a concurrent worker evicted this cached entry via Remove/Clear.
                        }
                    }

                    renderer.EndFrame();
                    iteration++;
                }
            }
            catch (Exception ex)
            {
                exceptions.Enqueue(ex);
            }
        }, ct);

        const int worker_count = 6;
        const int ops_per_worker = 80;
        var workers = new Task[worker_count];

        for (var w = 0; w < worker_count; w++)
        {
            var workerId = w;
            workers[w] = Task.Run(async () =>
            {
                try
                {
                    var rng = new Random(1337 + workerId);

                    for (var i = 0; i < ops_per_worker; i++)
                    {
                        var key = keys[rng.Next(keys.Length)];
                        var op = rng.Next(10);

                        switch (op)
                        {
                            case 0:
                            case 1:
                            case 2:
                                _ = cache.Get(key);
                                break;

                            case 3:
                            case 4:
                            case 5:
                                using (var opCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                                {
                                    var task = cache.GetAsync(key, opCts.Token);

                                    if ((i & 3) == 0)
                                        opCts.Cancel();

                                    try
                                    {
                                        _ = await task.ConfigureAwait(false);
                                    }
                                    catch (OperationCanceledException) when (opCts.IsCancellationRequested)
                                    {
                                        // Expected for interleaved caller cancellations.
                                    }
                                }

                                break;

                            case 6:
                            case 7:
                                _ = cache.TryGetCached(key, out _);
                                break;

                            case 8:
                                _ = cache.Remove(key);
                                break;

                            default:
                                cache.Clear();
                                break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    exceptions.Enqueue(ex);
                }
            }, ct);
        }

        await Task.WhenAll(workers);
        stopSignal.Cancel();
        await renderTask;

        Assert.Empty(exceptions);

        // Dispose cache and pump one final frame so deferred disposals attach and drain cleanly.
        cache.Dispose();
        Assert.Equal(1, renderer.TextureManager!.LiveTextureCount); // Only WhitePixel remains.

        renderer.BeginFrame();
        renderer.EndFrame();
        Assert.Equal(0, renderer.TextureManager.PendingUploadCount);

        renderer.Shutdown();

        Assert.Equal(0, backend.ActiveTextureCount);
        Assert.Equal(backend.CreateTextureCount, backend.ReleaseTextureCount);
        Assert.Equal(0, backend.ActiveTransferBufferCount);
        Assert.Equal(backend.CreateTransferBufferCount, backend.ReleaseTransferBufferCount);
        Assert.Equal(0, backend.ActiveSamplerCount);
    }

    private sealed class ConcurrentTrackingGpuBackend : StubGpuBackend
    {
        private readonly ConcurrentDictionary<nint, byte> activeTextures = new();
        private readonly ConcurrentDictionary<nint, byte[]> activeTransferBuffers = new();
        private readonly ConcurrentDictionary<nint, byte> activeSamplers = new();
        private int createTextureCount;
        private int releaseTextureCount;
        private int createTransferBufferCount;
        private int releaseTransferBufferCount;

        public int ActiveTextureCount => activeTextures.Count;

        public int ActiveTransferBufferCount => activeTransferBuffers.Count;

        public int ActiveSamplerCount => activeSamplers.Count;

        public int CreateTextureCount => Volatile.Read(ref createTextureCount);

        public int ReleaseTextureCount => Volatile.Read(ref releaseTextureCount);

        public int CreateTransferBufferCount => Volatile.Read(ref createTransferBufferCount);

        public int ReleaseTransferBufferCount => Volatile.Read(ref releaseTransferBufferCount);

        public override nint CreateTexture(nint device, in GpuTextureDescription description)
        {
            var handle = NextHandle();
            activeTextures.TryAdd(handle, 0);
            Interlocked.Increment(ref createTextureCount);
            return handle;
        }

        public override void ReleaseTexture(nint device, nint texture)
        {
            if (activeTextures.TryRemove(texture, out _))
                Interlocked.Increment(ref releaseTextureCount);
        }

        public override nint CreateSampler(nint device, TextureSamplerParameters parameters)
        {
            var handle = NextHandle();
            activeSamplers.TryAdd(handle, 0);
            return handle;
        }

        public override void ReleaseSampler(nint device, nint sampler)
            => activeSamplers.TryRemove(sampler, out _);

        public override nint CreateTransferBuffer(nint device, GpuTransferBufferUsage usage, uint sizeInBytes)
        {
            var handle = NextHandle();
            activeTransferBuffers[handle] = new byte[sizeInBytes];
            Interlocked.Increment(ref createTransferBufferCount);
            return handle;
        }

        public override void ReleaseTransferBuffer(nint device, nint transferBuffer)
        {
            if (activeTransferBuffers.TryRemove(transferBuffer, out _))
                Interlocked.Increment(ref releaseTransferBufferCount);
        }

        public override nint MapTransferBuffer(nint device, nint transferBuffer, bool cycle) => transferBuffer;

        public override void CopyToMappedBuffer(
            nint mappedDestination,
            int byteOffset,
            byte[] source,
            int sourceOffset,
            int byteCount)
        {
            if (activeTransferBuffers.TryGetValue(mappedDestination, out var buffer))
                Buffer.BlockCopy(source, sourceOffset, buffer, byteOffset, byteCount);
        }
    }
}
