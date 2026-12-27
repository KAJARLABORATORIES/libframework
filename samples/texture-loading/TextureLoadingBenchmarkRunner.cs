using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Platform;

namespace kajarlabs.Framework.Samples.TextureLoading;

internal static class TextureLoadingBenchmarkRunner
{
    private const string embedded_prefix = "kajarlabs.Framework.Samples.TextureLoading.Assets.Textures";
    private const int default_lookup_iterations = 200_000;
    private const int default_decode_iterations = 1_000;

    public static void Run(int customIterations)
    {
        var lookupIterations = customIterations > 0 ? customIterations : default_lookup_iterations;
        var decodeIterations = customIterations > 0 ? Math.Max(10, Math.Min(customIterations, 10_000)) : default_decode_iterations;

        using var assemblyProvider = new AssemblyResourceProvider(typeof(TextureLoadingBenchmarkRunner).Assembly, embedded_prefix);

        var pngBytes = assemblyProvider.GetBytes("pixel-emblem.png")
                       ?? throw new InvalidOperationException("Missing embedded PNG fixture 'pixel-emblem.png'.");
        var jpgBytes = assemblyProvider.GetBytes("gradient-card.jpg")
                       ?? throw new InvalidOperationException("Missing embedded JPEG fixture 'gradient-card.jpg'.");
        var tgaBytes = assemblyProvider.GetBytes("async-badge.tga")
                       ?? throw new InvalidOperationException("Missing embedded TGA fixture 'async-badge.tga'.");
        var bmpBytes = createSyntheticBmp(32, 32);

        using var memoryProvider = new MemoryResourceProvider();
        memoryProvider.Add("bench.png", pngBytes);
        memoryProvider.Add("bench.jpg", jpgBytes);
        memoryProvider.Add("bench.bmp", bmpBytes);
        memoryProvider.Add("bench.tga", tgaBytes);

        using var compositeProvider = new CompositeResourceProvider();
        compositeProvider.AddProvider(assemblyProvider, leaveOpen: true);
        compositeProvider.AddProvider(memoryProvider, leaveOpen: true);

        using var host = new HeadlessGameHost();
        using var cache = new TextureCache(host.Renderer, compositeProvider);

        // Prime cache for warm hit benchmarks.
        if (cache.Get("pixel-emblem") is null)
            throw new InvalidOperationException("Failed to prime TextureCache for benchmark.");

        Console.WriteLine("kajarlabs.Framework Phase 7 Resources & TextureCache Benchmark");
        Console.WriteLine("==============================================================");
        Console.WriteLine($"{"Benchmark",-42} {"Ops/sec",14} {"Avg Latency",14} {"Alloc B/op",12}");
        Console.WriteLine(new string('-', 86));

        runCase("TextureCache.Get (warm alias hit)", lookupIterations, () =>
        {
            if (cache.Get("pixel-emblem") is null)
                throw new InvalidOperationException("Unexpected cache miss.");
        });

        runCase("TextureCache.TryGetCached (warm hit)", lookupIterations, () =>
        {
            if (!cache.TryGetCached("pixel-emblem.png", out _))
                throw new InvalidOperationException("Unexpected cache miss.");
        });

        runCase("AssemblyResourceProvider.Exists (hit)", lookupIterations, () =>
        {
            if (!assemblyProvider.Exists("pixel-emblem.png"))
                throw new InvalidOperationException("Expected resource to exist.");
        });

        runCase("CompositeResourceProvider.Exists (hit)", lookupIterations, () =>
        {
            if (!compositeProvider.Exists("override-banner.png"))
                throw new InvalidOperationException("Expected resource to exist.");
        });

        runCase("CompositeResourceProvider.Exists (miss)", lookupIterations, () =>
        {
            if (compositeProvider.Exists("missing/asset.png"))
                throw new InvalidOperationException("Expected resource miss.");
        });

        using var decodeCache = new TextureCache(host.Renderer, memoryProvider);

        runCase("Decode PNG (StbImageNext + TextureCache)", decodeIterations, () =>
        {
            if (decodeCache.Get("bench.png") is null)
                throw new InvalidOperationException("PNG decode failed.");

            decodeCache.Remove("bench.png");
        });

        runCase("Decode JPEG (StbImageNext + TextureCache)", decodeIterations, () =>
        {
            if (decodeCache.Get("bench.jpg") is null)
                throw new InvalidOperationException("JPEG decode failed.");

            decodeCache.Remove("bench.jpg");
        });

        runCase("Decode BMP (StbImageNext + TextureCache)", decodeIterations, () =>
        {
            if (decodeCache.Get("bench.bmp") is null)
                throw new InvalidOperationException("BMP decode failed.");

            decodeCache.Remove("bench.bmp");
        });

        runCase("Decode TGA (StbImageNext + TextureCache)", decodeIterations, () =>
        {
            if (decodeCache.Get("bench.tga") is null)
                throw new InvalidOperationException("TGA decode failed.");

            decodeCache.Remove("bench.tga");
        });
    }

    private static void runCase(string label, int iterations, Action action)
    {
        var warmup = Math.Min(256, Math.Max(8, iterations / 20));

        for (var i = 0; i < warmup; i++)
            action();

        var allocBefore = GC.GetAllocatedBytesForCurrentThread();
        var startTimestamp = Stopwatch.GetTimestamp();

        for (var i = 0; i < iterations; i++)
            action();

        var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocBefore;

        var elapsedSeconds = Math.Max(elapsed.TotalSeconds, 1e-9);
        var opsPerSecond = iterations / elapsedSeconds;
        var avgNanoseconds = (elapsed.TotalNanoseconds) / iterations;
        var bytesPerOp = (double)allocatedBytes / iterations;

        var latencyText = avgNanoseconds >= 1_000.0
            ? string.Create(CultureInfo.InvariantCulture, $"{avgNanoseconds / 1_000.0:F2} us")
            : string.Create(CultureInfo.InvariantCulture, $"{avgNanoseconds:F1} ns");

        var opsText = string.Create(CultureInfo.InvariantCulture, $"{opsPerSecond:N0}");
        var allocText = string.Create(CultureInfo.InvariantCulture, $"{bytesPerOp:F1}");

        Console.WriteLine($"{label,-42} {opsText,14} {latencyText,14} {allocText,12}");
    }

    private static byte[] createSyntheticBmp(int width, int height)
    {
        var rowStride = ((width * 3) + 3) & ~3;
        var pixelDataSize = rowStride * height;
        var fileSize = 54 + pixelDataSize;
        var buffer = new byte[fileSize];

        // BITMAPFILEHEADER (14 bytes)
        buffer[0] = (byte)'B';
        buffer[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(2, 4), fileSize);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(10, 4), 54);

        // BITMAPINFOHEADER (40 bytes)
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(22, 4), height);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(28, 2), 24);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(34, 4), pixelDataSize);

        for (var y = 0; y < height; y++)
        {
            var rowOffset = 54 + (y * rowStride);

            for (var x = 0; x < width; x++)
            {
                var pixelOffset = rowOffset + (x * 3);
                buffer[pixelOffset + 0] = (byte)((x * 255) / Math.Max(1, width - 1));
                buffer[pixelOffset + 1] = (byte)((y * 255) / Math.Max(1, height - 1));
                buffer[pixelOffset + 2] = (byte)(((x + y) * 127) / Math.Max(1, width + height - 2));
            }
        }

        return buffer;
    }
}
