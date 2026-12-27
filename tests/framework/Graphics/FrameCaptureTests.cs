using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Tests.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace kajarlabs.Framework.Tests.Graphics;

public sealed class FrameCaptureTests
{
    [Fact]
    public void CapturedFrame_ValidatesDimensionsAndBufferLength()
    {
        var pixels = new byte[2 * 2 * 4];
        var frame = new CapturedFrame(2, 2, pixels);

        Assert.Equal(2, frame.Width);
        Assert.Equal(2, frame.Height);
        Assert.Equal(16, frame.Rgba8Pixels.Length);

        Assert.Throws<ArgumentOutOfRangeException>(() => new CapturedFrame(0, 2, pixels));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapturedFrame(2, 0, pixels));
        Assert.Throws<ArgumentNullException>(() => new CapturedFrame(2, 2, null!));
        Assert.Throws<ArgumentException>(() => new CapturedFrame(2, 2, new byte[4]));
    }

    [Fact]
    public async Task NullRenderer_CaptureFrameAsync_ReturnsNullAndHonorsCancellation()
    {
        using var renderer = new NullRenderer(64, 64);

        var frame = await renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);
        Assert.Null(frame);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => renderer.CaptureFrameAsync(cts.Token));
    }

    [Fact]
    public async Task SdlGpuRenderer_CaptureFrameAsync_Rgba8ReadbackReturnsPixelsAndReleasesResources()
    {
        var expected = new byte[]
        {
            10, 20, 30, 255,
            40, 50, 60, 128,
            70, 80, 90, 255,
            100, 110, 120, 200,
        };

        var backend = new CapturingStubGpuBackend(2, 2, GpuPixelFormatKind.Rgba8, expected);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 2);
        renderer.Initialize((nint)0x42);

        // Regular frame with no pending capture must not allocate a download transfer buffer.
        renderer.BeginFrame();
        renderer.EndFrame();
        Assert.Equal(0, backend.DownloadTransferBufferCreates);
        Assert.Equal(0, backend.DownloadFromTextureCalls);

        var captureTask = renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);
        Assert.False(captureTask.IsCompleted);

        renderer.BeginFrame();
        renderer.EndFrame();

        var frame = await captureTask;
        Assert.NotNull(frame);
        Assert.Equal(2, frame.Width);
        Assert.Equal(2, frame.Height);
        Assert.Equal(expected, frame.Rgba8Pixels.ToArray());

        Assert.Equal(1, backend.DownloadTransferBufferCreates);
        Assert.Equal(1, backend.DownloadTransferBufferReleases);
        Assert.Equal(1, backend.DownloadFromTextureCalls);
        Assert.Equal(1, backend.WaitForFencesCalls);
        Assert.Equal(1, backend.ReleaseFenceCalls);
    }

    [Fact]
    public async Task SdlGpuRenderer_CaptureFrameAsync_Bgra8SwizzlesToRgba8()
    {
        var bgraPixels = new byte[]
        {
            30, 20, 10, 255,
            60, 50, 40, 128,
        };

        var expectedRgba = new byte[]
        {
            10, 20, 30, 255,
            40, 50, 60, 128,
        };

        var backend = new CapturingStubGpuBackend(2, 1, GpuPixelFormatKind.Bgra8, bgraPixels);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 1);
        renderer.Initialize((nint)0x42);

        var captureTask = renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);

        renderer.BeginFrame();
        renderer.EndFrame();

        var frame = await captureTask;
        Assert.NotNull(frame);
        Assert.Equal(expectedRgba, frame.Rgba8Pixels.ToArray());
    }

    [Fact]
    public async Task SdlGpuRenderer_CaptureFrameAsync_UnsupportedPixelFormatReturnsNull()
    {
        var backend = new CapturingStubGpuBackend(2, 2, GpuPixelFormatKind.Unsupported, new byte[16]);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 2);
        renderer.Initialize((nint)0x42);

        var captureTask = renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);

        renderer.BeginFrame();
        renderer.EndFrame();

        var frame = await captureTask;
        Assert.Null(frame);
        Assert.Equal(0, backend.DownloadTransferBufferCreates);
        Assert.Equal(0, backend.DownloadFromTextureCalls);
    }

    [Fact]
    public async Task SdlGpuRenderer_CaptureFrameAsync_CancellationRemovesPendingRequest()
    {
        var backend = new CapturingStubGpuBackend(2, 2, GpuPixelFormatKind.Rgba8, new byte[16]);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 2);
        renderer.Initialize((nint)0x42);

        using var cts = new CancellationTokenSource();
        var captureTask = renderer.CaptureFrameAsync(cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => captureTask);

        renderer.BeginFrame();
        renderer.EndFrame();

        Assert.Equal(0, backend.DownloadTransferBufferCreates);
        Assert.Equal(0, backend.DownloadFromTextureCalls);
    }

    [Fact]
    public async Task SdlGpuRenderer_ShutdownCompletesPendingCapturesWithNull()
    {
        var backend = new CapturingStubGpuBackend(2, 2, GpuPixelFormatKind.Rgba8, new byte[16]);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 2);
        renderer.Initialize((nint)0x42);

        var captureTask = renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);
        renderer.Shutdown();

        var frame = await captureTask;
        Assert.Null(frame);
    }

    [Fact]
    public async Task SdlGpuRenderer_CaptureFrameAsync_WhenWindowMinimized_ReturnsNullImmediately()
    {
        var backend = new CapturingStubGpuBackend(2, 2, GpuPixelFormatKind.Rgba8, new byte[16]);
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, 2, 2);
        renderer.Initialize((nint)0x42);

        backend.Minimized = true;
        renderer.RefreshSurface();

        var captureTask = renderer.CaptureFrameAsync(TestContext.Current.CancellationToken);
        renderer.BeginFrame();
        renderer.EndFrame();

        var frame = await captureTask;
        Assert.Null(frame);
        Assert.Equal(0, backend.DownloadTransferBufferCreates);
    }

    private sealed class CapturingStubGpuBackend : StubGpuBackend
    {
        private readonly GpuPixelFormatKind pixelKind;
        private readonly byte[] readbackBytes;
        private readonly HashSet<nint> downloadBuffers = [];

        public CapturingStubGpuBackend(int width, int height, GpuPixelFormatKind pixelKind, byte[] readbackBytes)
        {
            PixelWidth = width;
            PixelHeight = height;
            this.pixelKind = pixelKind;
            this.readbackBytes = readbackBytes;
        }

        public int DownloadTransferBufferCreates { get; private set; }

        public int DownloadTransferBufferReleases { get; private set; }

        public int DownloadFromTextureCalls { get; private set; }

        public int WaitForFencesCalls { get; private set; }

        public int ReleaseFenceCalls { get; private set; }

        public bool Minimized { get; set; }

        public override bool IsWindowMinimized(nint windowHandle) => Minimized;

        public override GpuPixelFormatKind GetPixelFormatKind(GpuTextureFormat format) => pixelKind;

        public override nint CreateTransferBuffer(nint device, GpuTransferBufferUsage usage, uint sizeInBytes)
        {
            var handle = base.CreateTransferBuffer(device, usage, sizeInBytes);

            if (usage == GpuTransferBufferUsage.Download)
            {
                DownloadTransferBufferCreates++;
                downloadBuffers.Add(handle);
            }

            return handle;
        }

        public override void ReleaseTransferBuffer(nint device, nint transferBuffer)
        {
            if (downloadBuffers.Remove(transferBuffer))
                DownloadTransferBufferReleases++;
        }

        public override void DownloadFromTexture(
            nint copyPass,
            in GpuTextureRegion source,
            in GpuTextureUploadSource destination)
        {
            DownloadFromTextureCalls++;
        }

        public override void CopyFromMappedBuffer(
            nint mappedSource,
            int byteOffset,
            byte[] destination,
            int destinationOffset,
            int byteCount)
        {
            Buffer.BlockCopy(readbackBytes, 0, destination, destinationOffset, Math.Min(byteCount, readbackBytes.Length));
        }

        public override bool WaitForFences(nint device, ReadOnlySpan<nint> fences)
        {
            WaitForFencesCalls++;
            return true;
        }

        public override void ReleaseFence(nint device, nint fence)
        {
            ReleaseFenceCalls++;
        }
    }
}
