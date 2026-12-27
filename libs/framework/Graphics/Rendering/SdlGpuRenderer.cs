using System.Numerics;
using kajarlabs.Framework.Numerics;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Graphics.Rendering;

internal sealed class SdlGpuRenderer : IHostRenderer
{
    private static readonly RectangleF full_texture_coords = new(0f, 0f, 1f, 1f);
    private readonly IGpuBackend backend;
    private readonly int maxQuadsPerBatch;
    private readonly Lock viewportLock = new();
    private readonly Lock captureLock = new();
    private readonly List<PendingCapture> pendingCaptures = [];
    private GpuPipelineCache? pipelineCache;
    private GpuSamplerCache? samplerCache;
    private GpuTextureManager? textureManager;
    private GpuQuadBatcher? quadBatcher;
    private GpuOffscreenFrame activeFrame;
    private bool hasActiveFrame;
    private int pendingCaptureCount;
    private int lastFrameDrawCallCount;
    private int lastFrameQuadCount;
    private int disposed;

    public SdlGpuRenderer(
        IGpuBackend backend,
        ILogger logger,
        int initialWidth = 0,
        int initialHeight = 0,
        int maxQuadsPerBatch = GpuQuadBatcher.DEFAULT_MAX_QUADS_PER_BATCH)
    {
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(logger);

        if (maxQuadsPerBatch <= 0 || maxQuadsPerBatch > GpuQuadBatcher.MAX_QUADS_WITH_16BIT_INDICES)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxQuadsPerBatch),
                maxQuadsPerBatch,
                $"Batch capacity must be in [1, {GpuQuadBatcher.MAX_QUADS_WITH_16BIT_INDICES}].");
        }

        this.backend = backend;
        this.maxQuadsPerBatch = maxQuadsPerBatch;
        Context = new GpuDeviceContext(backend, logger);
        Viewport = new Viewport(Math.Max(0, initialWidth), Math.Max(0, initialHeight));
    }

    public Viewport Viewport
    {
        get
        {
            lock (viewportLock)
                return field;
        }
        private set
        {
            lock (viewportLock)
                field = value;
        }
    }

    public ITexture WhitePixel
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            var manager = Volatile.Read(ref textureManager)
                ?? throw new InvalidOperationException("Renderer texture manager is not initialized.");

            return manager.WhitePixel;
        }
    }

    public int LastFrameDrawCallCount => Volatile.Read(ref lastFrameDrawCallCount);

    public int LastFrameQuadCount => Volatile.Read(ref lastFrameQuadCount);

    internal GpuDeviceContext Context { get; }

    internal GpuPipelineCache? PipelineCache => Volatile.Read(ref pipelineCache);

    internal GpuSamplerCache? SamplerCache => Volatile.Read(ref samplerCache);

    internal GpuTextureManager? TextureManager => Volatile.Read(ref textureManager);

    internal GpuQuadBatcher? QuadBatcher => Volatile.Read(ref quadBatcher);

    public ITexture CreateTexture(int width, int height)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var manager = Volatile.Read(ref textureManager)
            ?? throw new InvalidOperationException("Renderer texture manager is not initialized.");

        return manager.CreateTexture(width, height);
    }

    public void Initialize(nint windowHandle)
    {
        Context.Initialize(windowHandle);

        var (width, height) = Context.SurfaceSize;

        if (width > 0 && height > 0)
            Viewport = new Viewport(width, height);

        var createdPipelineCache = new GpuPipelineCache(backend, Context.DeviceHandle, Context.SupportedShaderFormats);
        var createdSamplerCache = new GpuSamplerCache(backend, Context.DeviceHandle);
        var createdTextureManager = new GpuTextureManager(backend, Context.DeviceHandle);
        var createdQuadBatcher = new GpuQuadBatcher(
            backend,
            Context.DeviceHandle,
            createdPipelineCache,
            createdSamplerCache,
            Context.OffscreenColorFormat,
            createdTextureManager,
            maxQuadsPerBatch);

        Interlocked.Exchange(ref quadBatcher, createdQuadBatcher)?.Dispose();
        Interlocked.Exchange(ref pipelineCache, createdPipelineCache)?.Dispose();
        Interlocked.Exchange(ref samplerCache, createdSamplerCache)?.Dispose();
        Interlocked.Exchange(ref textureManager, createdTextureManager)?.Dispose();
    }

    public void BeginFrame(Viewport? viewport = null)
    {
        hasActiveFrame = false;

        Volatile.Read(ref textureManager)?.CollectCompletedDisposals();

        if (!Context.BeginOffscreenFrame(out activeFrame))
        {
            if (viewport is { } fallbackViewport)
                Viewport = fallbackViewport;

            Volatile.Write(ref lastFrameDrawCallCount, 0);
            Volatile.Write(ref lastFrameQuadCount, 0);

            if (Volatile.Read(ref pendingCaptureCount) > 0)
                failAllPendingCaptures();

            return;
        }

        hasActiveFrame = true;
        var frameViewport = new Viewport(activeFrame.Width, activeFrame.Height);
        Viewport = frameViewport;

        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.BeginFrame(in activeFrame, frameViewport);
    }

    public void Clear(Color4 color)
    {
        if (!hasActiveFrame)
            return;

        Volatile.Read(ref quadBatcher)?.SetClearColor(color);
    }

    public void SetBlending(BlendingParameters blending)
        => Volatile.Read(ref quadBatcher)?.SetBlending(blending);

    public void SetSampler(TextureSamplerParameters sampler)
        => Volatile.Read(ref quadBatcher)?.SetSampler(sampler);

    public void SetScissor(RectangleI? scissor)
        => Volatile.Read(ref quadBatcher)?.SetScissor(scissor);

    public void PushMasking(in MaskingParameters masking)
        => Volatile.Read(ref quadBatcher)?.PushMasking(in masking);

    public void PopMasking()
        => Volatile.Read(ref quadBatcher)?.PopMasking();

    public void SetProjection(Matrix4x4? projection)
        => Volatile.Read(ref quadBatcher)?.SetProjection(projection);

    public void DrawQuad(ITexture texture, RectangleF destination, Color4 color)
        => DrawQuad(texture, Quad.FromRectangle(destination), full_texture_coords, color);

    public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color)
        => DrawQuad(texture, Quad.FromRectangle(destination), full_texture_coords, in color);

    public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color)
        => DrawQuad(texture, Quad.FromRectangle(destination), textureCoords, color);

    public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color)
        => DrawQuad(texture, Quad.FromRectangle(destination), textureCoords, in color);

    public void DrawQuad(ITexture texture, Quad destination, Color4 color)
        => DrawQuad(texture, destination, full_texture_coords, color);

    public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color)
        => DrawQuad(texture, destination, full_texture_coords, in color);

    public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawQuad(texture, destination, textureCoords, color);
    }

    public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawQuad(texture, destination, textureCoords, in color);
    }

    public void DrawMsdfQuad(
        ITexture texture,
        RectangleF destination,
        RectangleF textureCoords,
        Color4 color,
        in MsdfRenderParameters parameters)
        => DrawMsdfQuad(texture, Quad.FromRectangle(destination), textureCoords, color, in parameters);

    public void DrawMsdfQuad(
        ITexture texture,
        RectangleF destination,
        RectangleF textureCoords,
        in ColorInfo color,
        in MsdfRenderParameters parameters)
        => DrawMsdfQuad(texture, Quad.FromRectangle(destination), textureCoords, in color, in parameters);

    public void DrawMsdfQuad(
        ITexture texture,
        Quad destination,
        RectangleF textureCoords,
        Color4 color,
        in MsdfRenderParameters parameters)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawMsdfQuad(texture, destination, textureCoords, color, in parameters);
    }

    public void DrawMsdfQuad(
        ITexture texture,
        Quad destination,
        RectangleF textureCoords,
        in ColorInfo color,
        in MsdfRenderParameters parameters)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawMsdfQuad(texture, destination, textureCoords, in color, in parameters);
    }

    public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        => DrawRoundedRect(Quad.FromRectangle(destination), in fillColor, in parameters);

    public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawRoundedRect(destination, in fillColor, in parameters);
    }

    public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        => DrawRoundedBorder(Quad.FromRectangle(destination), in borderColor, in parameters);

    public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawRoundedBorder(destination, in borderColor, in parameters);
    }

    public void DrawEdgeEffect(
        RectangleF destination,
        Matrix3x2 matrixInverse,
        Vector2 size,
        CornerRadius cornerRadius,
        in EdgeEffectParameters parameters,
        float smoothness = 1f)
        => DrawEdgeEffect(Quad.FromRectangle(destination), matrixInverse, size, cornerRadius, in parameters, smoothness);

    public void DrawEdgeEffect(
        Quad destination,
        Matrix3x2 matrixInverse,
        Vector2 size,
        CornerRadius cornerRadius,
        in EdgeEffectParameters parameters,
        float smoothness = 1f)
    {
        var batcher = Volatile.Read(ref quadBatcher)
            ?? throw new InvalidOperationException("Renderer quad batcher is not initialized.");

        batcher.DrawEdgeEffect(destination, matrixInverse, size, cornerRadius, in parameters, smoothness);
    }

    public void EndFrame(bool faulted = false)
    {
        if (!hasActiveFrame)
            return;

        hasActiveFrame = false;

        var batcher = Volatile.Read(ref quadBatcher);
        batcher?.EndFrame(faulted);

        if (faulted)
        {
            Volatile.Write(ref lastFrameDrawCallCount, 0);
            Volatile.Write(ref lastFrameQuadCount, 0);
            Context.CancelOffscreenFrame(in activeFrame);
            activeFrame = default;
            return;
        }

        var textures = Volatile.Read(ref textureManager);
        var texturesNeedFence = textures is { HasUnfencedDisposals: true };
        List<PendingCapture>? capturesToFulfill = null;

        if (Volatile.Read(ref pendingCaptureCount) > 0)
            capturesToFulfill = drainPendingCaptures();

        var captureTransferBuffer = nint.Zero;
        var capturePixelKind = GpuPixelFormatKind.Unsupported;
        var captureWidth = activeFrame.Width;
        var captureHeight = activeFrame.Height;
        var captureByteCount = 0;
        var captureDevice = nint.Zero;

        if (capturesToFulfill is not null)
        {
            capturePixelKind = backend.GetPixelFormatKind(Context.OffscreenColorFormat);
            captureDevice = Context.DeviceHandle;

            if (capturePixelKind != GpuPixelFormatKind.Unsupported
                && captureDevice != nint.Zero
                && captureWidth > 0
                && captureHeight > 0)
            {
                captureByteCount = checked(captureWidth * captureHeight * 4);
                captureTransferBuffer = backend.CreateTransferBuffer(
                    captureDevice,
                    GpuTransferBufferUsage.Download,
                    (uint)captureByteCount);

                if (captureTransferBuffer != nint.Zero)
                {
                    var copyPass = backend.BeginCopyPass(activeFrame.CommandBuffer);

                    if (copyPass != nint.Zero)
                    {
                        var source = new GpuTextureRegion(
                            activeFrame.ColorTargetTexture,
                            0,
                            0,
                            (uint)captureWidth,
                            (uint)captureHeight);

                        var destination = new GpuTextureUploadSource(
                            captureTransferBuffer,
                            0,
                            (uint)captureWidth,
                            (uint)captureHeight);

                        backend.DownloadFromTexture(copyPass, in source, in destination);
                        backend.EndCopyPass(copyPass);
                    }
                    else
                    {
                        backend.ReleaseTransferBuffer(captureDevice, captureTransferBuffer);
                        captureTransferBuffer = nint.Zero;
                    }
                }
            }
        }

        var acquireFence = texturesNeedFence || captureTransferBuffer != nint.Zero;
        Context.EndOffscreenFrame(in activeFrame, acquireFence, out var submittedFence);

        if (texturesNeedFence && submittedFence != nint.Zero)
            textures?.AttachDisposalsToFence(submittedFence);

        if (capturesToFulfill is not null)
        {
            CapturedFrame? capturedFrame = null;

            try
            {
                if (captureTransferBuffer != nint.Zero && submittedFence != nint.Zero)
                {
                    Span<nint> fences = [submittedFence];

                    if (backend.WaitForFences(captureDevice, fences))
                    {
                        var mapped = backend.MapTransferBuffer(captureDevice, captureTransferBuffer, cycle: false);

                        if (mapped != nint.Zero)
                        {
                            try
                            {
                                var pixels = new byte[captureByteCount];
                                backend.CopyFromMappedBuffer(mapped, 0, pixels, 0, captureByteCount);

                                if (capturePixelKind == GpuPixelFormatKind.Bgra8)
                                    swizzleBgraToRgba(pixels);

                                capturedFrame = new CapturedFrame(captureWidth, captureHeight, pixels);
                            }
                            finally
                            {
                                backend.UnmapTransferBuffer(captureDevice, captureTransferBuffer);
                            }
                        }
                    }
                }
            }
            finally
            {
                if (captureTransferBuffer != nint.Zero)
                    backend.ReleaseTransferBuffer(captureDevice, captureTransferBuffer);

                if (!texturesNeedFence && submittedFence != nint.Zero)
                    backend.ReleaseFence(captureDevice, submittedFence);
            }

            completeCaptures(capturesToFulfill, capturedFrame);
        }

        Volatile.Write(ref lastFrameDrawCallCount, batcher?.LastFrameDrawCallCount ?? 0);
        Volatile.Write(ref lastFrameQuadCount, batcher?.LastFrameQuadCount ?? 0);
        activeFrame = default;
    }

    public bool Present() => Context.PresentLatestFrame();

    public void Resize(int width, int height)
    {
        Context.HandleResize(width, height);
        Viewport = new Viewport(Math.Max(0, width), Math.Max(0, height));
    }

    public void RefreshSurface()
    {
        Context.RefreshSurfaceMetrics();

        var (width, height) = Context.SurfaceSize;

        if (width > 0 && height > 0)
            Viewport = new Viewport(width, height);
    }

    public Task<CapturedFrame?> CaptureFrameAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<CapturedFrame?>(cancellationToken);

        PendingCapture pending;

        lock (captureLock)
        {
            if (Volatile.Read(ref disposed) != 0 || Context.LifecycleState != GpuDeviceLifecycleState.Initialized)
                return Task.FromResult<CapturedFrame?>(null);

            pending = new PendingCapture(this);
            pendingCaptures.Add(pending);
            Volatile.Write(ref pendingCaptureCount, pendingCaptures.Count);
        }

        if (cancellationToken.CanBeCanceled)
            pending.RegisterCancellation(cancellationToken);

        return pending.Completion.Task;
    }

    internal nint GetOrCreatePipeline(GpuGraphicsPipelineKey key)
    {
        var cache = Volatile.Read(ref pipelineCache)
            ?? throw new InvalidOperationException("Renderer pipeline cache is not initialized.");

        return cache.GetOrCreatePipeline(key);
    }

    internal nint GetOrCreateSampler(TextureSamplerParameters parameters)
    {
        var cache = Volatile.Read(ref samplerCache)
            ?? throw new InvalidOperationException("Renderer sampler cache is not initialized.");

        return cache.GetOrCreateSampler(parameters);
    }

    public void Shutdown()
    {
        failAllPendingCaptures();
        Context.WaitForIdle();
        disposeRenderingCaches();
        Context.Shutdown();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        failAllPendingCaptures();
        Context.WaitForIdle();
        disposeRenderingCaches();
        Context.Dispose();
    }

    private void disposeRenderingCaches()
    {
        Interlocked.Exchange(ref quadBatcher, null)?.Dispose();
        Interlocked.Exchange(ref textureManager, null)?.Dispose();
        Interlocked.Exchange(ref samplerCache, null)?.Dispose();
        Interlocked.Exchange(ref pipelineCache, null)?.Dispose();
    }

    private List<PendingCapture>? drainPendingCaptures()
    {
        List<PendingCapture> drained;

        lock (captureLock)
        {
            if (pendingCaptures.Count == 0)
            {
                Volatile.Write(ref pendingCaptureCount, 0);
                return null;
            }

            drained = new List<PendingCapture>(pendingCaptures.Count);

            for (var i = 0; i < pendingCaptures.Count; i++)
            {
                var entry = pendingCaptures[i];

                if (!entry.Completion.Task.IsCompleted)
                    drained.Add(entry);
            }

            pendingCaptures.Clear();
            Volatile.Write(ref pendingCaptureCount, 0);
        }

        return drained.Count > 0 ? drained : null;
    }

    private void removePendingCapture(PendingCapture pending)
    {
        lock (captureLock)
        {
            if (pendingCaptures.Remove(pending))
                Volatile.Write(ref pendingCaptureCount, pendingCaptures.Count);
        }
    }

    private void failAllPendingCaptures()
    {
        var drained = drainPendingCaptures();

        if (drained is not null)
            completeCaptures(drained, null);
    }

    private static void completeCaptures(List<PendingCapture> captures, CapturedFrame? frame)
    {
        for (var i = 0; i < captures.Count; i++)
            captures[i].Complete(frame);
    }

    private static void swizzleBgraToRgba(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
    }

    private sealed class PendingCapture(SdlGpuRenderer owner)
    {
        private CancellationTokenRegistration cancellationRegistration;

        public TaskCompletionSource<CapturedFrame?> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void RegisterCancellation(CancellationToken cancellationToken)
        {
            cancellationRegistration = cancellationToken.Register(
                static (state, ct) =>
                {
                    var capture = (PendingCapture)state!;
                    capture.cancel(ct);
                },
                this);
        }

        public void Complete(CapturedFrame? frame)
        {
            cancellationRegistration.Dispose();
            Completion.TrySetResult(frame);
        }

        private void cancel(CancellationToken cancellationToken)
        {
            owner.removePendingCapture(this);
            Completion.TrySetCanceled(cancellationToken);
        }
    }
}
