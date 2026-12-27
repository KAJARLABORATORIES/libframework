using System.Numerics;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Graphics.Rendering;

internal sealed class NullRenderer : IHostRenderer
{
    private const int max_mask_stack_depth = 32;
    private static readonly RectangleF full_texture_coords = new(0f, 0f, 1f, 1f);
    private readonly Lock stateLock = new();
    private readonly NullTexture whitePixel = new(1, 1, allowUserDispose: false);
    private long completedFrames;
    private int resizeCount;
    private int lastFrameDrawCallCount;
    private int lastFrameQuadCount;
    private int frameDrawCallCount;
    private int frameQuadCount;
    private int queuedQuadCount;
    private ITexture? currentTexture;
    private QuadShaderMode currentShaderMode;
    private MsdfRenderParameters currentMsdfParameters;
    private GpuRoundedShapeUniform currentRoundedShapeUniform;
    private GpuEdgeEffectUniform currentEdgeEffectUniform;
    private int maskStackDepth;
    private BlendingParameters currentBlending = BlendingParameters.ALPHA;
    private TextureSamplerParameters currentSampler = TextureSamplerParameters.LINEAR_CLAMP;
    private RectangleI? currentScissor;
    private Matrix4x4? currentProjection;
    private int disposed;

    public NullRenderer(int initialWidth = 0, int initialHeight = 0)
    {
        Viewport = new Viewport(Math.Max(0, initialWidth), Math.Max(0, initialHeight));
        whitePixel.SetData([255, 255, 255, 255]);
    }

    public Viewport Viewport
    {
        get
        {
            lock (stateLock)
                return field;
        }

        private set;
    }

    internal Color4 LastClearColor
    {
        get
        {
            lock (stateLock)
                return field;
        }

        private set;
    } = Color4.BLACK;

    internal long CompletedFrames => Volatile.Read(ref completedFrames);

    internal int ResizeCount => Volatile.Read(ref resizeCount);

    public ITexture WhitePixel => whitePixel;

    public int LastFrameDrawCallCount => Volatile.Read(ref lastFrameDrawCallCount);

    public int LastFrameQuadCount => Volatile.Read(ref lastFrameQuadCount);

    public ITexture CreateTexture(int width, int height)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        TextureValidation.ValidateDimensions(width, height);
        return new NullTexture(width, height);
    }

    public void Initialize(nint windowHandle)
    {
    }

    public void BeginFrame(Viewport? viewport = null)
    {
        lock (stateLock)
        {
            if (viewport is { } resolvedViewport)
                Viewport = resolvedViewport;

            currentBlending = BlendingParameters.ALPHA;
            currentSampler = TextureSamplerParameters.LINEAR_CLAMP;
            currentScissor = null;
            currentProjection = null;
            currentTexture = null;
            currentShaderMode = QuadShaderMode.Sprite2D;
            currentMsdfParameters = default;
            currentRoundedShapeUniform = default;
            currentEdgeEffectUniform = default;
            maskStackDepth = 0;
            queuedQuadCount = 0;
            frameDrawCallCount = 0;
            frameQuadCount = 0;
        }
    }

    public void Clear(Color4 color)
    {
        lock (stateLock)
        {
            LastClearColor = color;
            queuedQuadCount = 0;
        }
    }

    public void SetBlending(BlendingParameters blending)
    {
        lock (stateLock)
        {
            if (currentBlending == blending)
                return;

            flushNullBatchLocked();
            currentBlending = blending;
        }
    }

    public void SetSampler(TextureSamplerParameters sampler)
    {
        lock (stateLock)
        {
            if (currentSampler == sampler)
                return;

            flushNullBatchLocked();
            currentSampler = sampler;
        }
    }

    public void SetScissor(RectangleI? scissor)
    {
        lock (stateLock)
        {
            if (currentScissor == scissor)
                return;

            flushNullBatchLocked();
            currentScissor = scissor;
        }
    }

    public void PushMasking(in MaskingParameters masking)
    {
        masking.Validate(nameof(masking));

        lock (stateLock)
        {
            if (maskStackDepth >= max_mask_stack_depth)
                throw new InvalidOperationException($"Maximum analytical masking stack depth ({max_mask_stack_depth}) exceeded.");

            flushNullBatchLocked();
            maskStackDepth++;
        }
    }

    public void PopMasking()
    {
        lock (stateLock)
        {
            if (maskStackDepth == 0)
                throw new InvalidOperationException("Cannot pop masking state when the masking stack is empty.");

            flushNullBatchLocked();
            maskStackDepth--;
        }
    }

    public void SetProjection(Matrix4x4? projection)
    {
        lock (stateLock)
        {
            if (currentProjection == projection)
                return;

            flushNullBatchLocked();
            currentProjection = projection;
        }
    }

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
        MsdfRenderParameters unused = default;
        queueQuad(texture, QuadShaderMode.Sprite2D, in unused);
    }

    public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color)
    {
        MsdfRenderParameters unused = default;
        queueQuad(texture, QuadShaderMode.Sprite2D, in unused);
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
        parameters.Validate(nameof(parameters));
        queueQuad(texture, QuadShaderMode.MsdfText2D, in parameters);
    }

    public void DrawMsdfQuad(
        ITexture texture,
        Quad destination,
        RectangleF textureCoords,
        in ColorInfo color,
        in MsdfRenderParameters parameters)
    {
        parameters.Validate(nameof(parameters));
        queueQuad(texture, QuadShaderMode.MsdfText2D, in parameters);
    }

    public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        => DrawRoundedRect(Quad.FromRectangle(destination), in fillColor, in parameters);

    public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
    {
        parameters.Validate(nameof(parameters));
        var shapeUniform = parameters.ToFragmentUniform(borderOnly: false);
        queueRoundedShape(in shapeUniform);
    }

    public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        => DrawRoundedBorder(Quad.FromRectangle(destination), in borderColor, in parameters);

    public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
    {
        parameters.Validate(nameof(parameters));
        var shapeUniform = parameters.ToFragmentUniform(borderOnly: true);
        queueRoundedShape(in shapeUniform);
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
        parameters.Validate(nameof(parameters));

        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X < 0f || size.Y < 0f)
            throw new ArgumentOutOfRangeException(nameof(size), size, "Edge effect size components must be finite and non-negative.");

        cornerRadius.ValidateNonNegativeFinite(nameof(cornerRadius));

        if (!float.IsFinite(smoothness) || smoothness < 0f)
            throw new ArgumentOutOfRangeException(nameof(smoothness), smoothness, "Smoothness must be finite and non-negative.");

        if (!parameters.IsVisible || size.X <= 0f || size.Y <= 0f)
            return;

        var uniform = parameters.ToFragmentUniform(matrixInverse, size, cornerRadius, smoothness);
        queueEdgeEffect(in uniform);
    }

    private void queueEdgeEffect(in GpuEdgeEffectUniform edgeEffectUniform)
    {
        lock (stateLock)
        {
            var effectiveScissor = currentScissor is { } scissor
                ? RectangleI.Intersect(scissor, Viewport.Bounds)
                : Viewport.Bounds;

            if (effectiveScissor.IsEmpty)
                return;

            if (queuedQuadCount > 0
                && (currentShaderMode != QuadShaderMode.EdgeEffect2D
                    || currentEdgeEffectUniform != edgeEffectUniform))
            {
                flushNullBatchLocked();
            }

            currentTexture = null;
            currentShaderMode = QuadShaderMode.EdgeEffect2D;
            currentEdgeEffectUniform = edgeEffectUniform;
            queuedQuadCount++;
        }
    }

    private void queueRoundedShape(in GpuRoundedShapeUniform shapeUniform)
    {
        lock (stateLock)
        {
            var effectiveScissor = currentScissor is { } scissor
                ? RectangleI.Intersect(scissor, Viewport.Bounds)
                : Viewport.Bounds;

            if (effectiveScissor.IsEmpty)
                return;

            if (queuedQuadCount > 0
                && (currentShaderMode != QuadShaderMode.RoundedShape2D
                    || currentRoundedShapeUniform != shapeUniform))
            {
                flushNullBatchLocked();
            }

            currentTexture = null;
            currentShaderMode = QuadShaderMode.RoundedShape2D;
            currentRoundedShapeUniform = shapeUniform;
            queuedQuadCount++;
        }
    }

    private void queueQuad(ITexture texture, QuadShaderMode shaderMode, in MsdfRenderParameters msdfParameters)
    {
        ArgumentNullException.ThrowIfNull(texture);

        while (texture is ITextureWrapper wrapper)
            texture = wrapper.Underlying;

        if (texture is not NullTexture nullTexture)
            throw new ArgumentException("Texture does not belong to this headless renderer.", nameof(texture));

        ObjectDisposedException.ThrowIf(nullTexture.IsDisposed, texture);

        lock (stateLock)
        {
            var effectiveScissor = currentScissor is { } scissor
                ? RectangleI.Intersect(scissor, Viewport.Bounds)
                : Viewport.Bounds;

            if (effectiveScissor.IsEmpty)
                return;

            if (queuedQuadCount > 0
                && (!ReferenceEquals(currentTexture, texture)
                    || currentShaderMode != shaderMode
                    || (shaderMode == QuadShaderMode.MsdfText2D && currentMsdfParameters != msdfParameters)))
            {
                flushNullBatchLocked();
            }

            currentTexture = texture;
            currentShaderMode = shaderMode;

            if (shaderMode == QuadShaderMode.MsdfText2D)
                currentMsdfParameters = msdfParameters;

            queuedQuadCount++;
        }
    }

    public void EndFrame(bool faulted = false)
    {
        if (faulted)
        {
            lock (stateLock)
            {
                queuedQuadCount = 0;
                maskStackDepth = 0;
                Volatile.Write(ref lastFrameDrawCallCount, 0);
                Volatile.Write(ref lastFrameQuadCount, 0);
            }

            return;
        }

        lock (stateLock)
        {
            flushNullBatchLocked();
            maskStackDepth = 0;
            Volatile.Write(ref lastFrameDrawCallCount, frameDrawCallCount);
            Volatile.Write(ref lastFrameQuadCount, frameQuadCount);
        }

        Interlocked.Increment(ref completedFrames);
    }

    private void flushNullBatchLocked()
    {
        if (queuedQuadCount == 0)
            return;

        frameDrawCallCount++;
        frameQuadCount += queuedQuadCount;
        queuedQuadCount = 0;
    }

    public bool Present() => false;

    public void Resize(int width, int height)
    {
        var clampedWidth = Math.Max(0, width);
        var clampedHeight = Math.Max(0, height);

        lock (stateLock)
            Viewport = new Viewport(clampedWidth, clampedHeight);

        Interlocked.Increment(ref resizeCount);
    }

    public void RefreshSurface()
    {
    }

    public Task<CapturedFrame?> CaptureFrameAsync(CancellationToken cancellationToken = default)
        => cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<CapturedFrame?>(cancellationToken)
            : Task.FromResult<CapturedFrame?>(null);

    public void Shutdown()
    {
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        whitePixel.ForceDispose();
    }

    private sealed class NullTexture : ITexture
    {
        private readonly bool allowUserDispose;
        private int disposed;

        public NullTexture(int width, int height, bool allowUserDispose = true)
        {
            Width = width;
            Height = height;
            this.allowUserDispose = allowUserDispose;
        }

        public int Width { get; }

        public int Height { get; }

        internal bool IsDisposed => Volatile.Read(ref disposed) != 0;

        public void SetData(ReadOnlySpan<byte> rgba8Pixels)
            => SetData(new RectangleI(0, 0, Width, Height), rgba8Pixels);

        public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            TextureValidation.ValidateUpload(Width, Height, region, rgba8Pixels.Length);
        }

        public void Dispose()
        {
            if (allowUserDispose)
                Interlocked.Exchange(ref disposed, 1);
        }

        internal void ForceDispose() => Interlocked.Exchange(ref disposed, 1);
    }
}
