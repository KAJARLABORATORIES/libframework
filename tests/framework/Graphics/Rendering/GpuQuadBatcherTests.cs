using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Graphics.Rendering.Vertices;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Tests.TestUtilities;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Tests.Graphics.Rendering;

public sealed class GpuQuadBatcherTests
{
    private static readonly nint fake_device = new(0x3000);
    private static readonly GpuTextureFormat color_format = new(12);

    [Fact]
    public void ConstructorUploadsStaticQuadIndexBufferOnceWithExpectedPattern()
    {
        var backend = new BatcherRecordingBackend();
        using var pipelines = new GpuPipelineCache(backend, fake_device, GpuShaderFormats.SpirV);
        using var samplers = new GpuSamplerCache(backend, fake_device);
        using var batcher = new GpuQuadBatcher(backend, fake_device, pipelines, samplers, color_format, maxQuadsPerBatch: 3);

        Assert.Single(backend.CreatedVertexBuffers);
        Assert.Single(backend.CreatedIndexBuffers);

        // Index upload transfer buffer is released right after initial upload; only vertex transfer buffer stays live.
        Assert.Single(backend.LiveTransferBuffers);
        Assert.Single(backend.IndexUploads);
        Assert.Equal(
            new ushort[] { 0, 1, 2, 2, 3, 0, 4, 5, 6, 6, 7, 4, 8, 9, 10, 10, 11, 8 },
            backend.IndexUploads[0]);
    }

    [Fact]
    public void EmptyFrameIssuesZeroDrawCallsAndZeroVertexUploads()
    {
        var backend = new BatcherRecordingBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        backend.VertexUploads.Clear();
        backend.DrawCalls.Clear();

        renderer.BeginFrame();
        renderer.Clear(Color4.GREEN);
        renderer.EndFrame();

        Assert.Empty(backend.VertexUploads);
        Assert.Empty(backend.DrawCalls);
        Assert.Equal(0, renderer.LastFrameDrawCallCount);
        Assert.Equal(0, renderer.LastFrameQuadCount);
        Assert.Equal(1, backend.ClearColorTargetCount);
        Assert.Equal(Color4.GREEN, backend.LastClearColorTargetColor);
    }

    [Fact]
    public void DrawQuadPacksVerticesUvsColorAndPushesViewportOrthographicProjection()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var texture = renderer.CreateTexture(16, 16);
        texture.SetData(new byte[16 * 16 * 4]);

        var tint = new Color4(0.25f, 0.5f, 0.75f, 0.9f);
        var destination = new RectangleF(10f, 20f, 100f, 50f);
        var uvs = new RectangleF(0.25f, 0.5f, 0.5f, 0.25f);

        renderer.BeginFrame();
        renderer.Clear(Color4.BLACK);
        renderer.DrawQuad(texture, destination, uvs, tint);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(1, renderer.LastFrameQuadCount);
        Assert.Single(backend.DrawCalls);
        Assert.Single(backend.VertexUploads);

        var draw = backend.DrawCalls[0];
        Assert.Equal(6u, draw.NumIndices);
        Assert.Equal(1u, draw.NumInstances);
        Assert.Equal(0u, draw.FirstIndex);
        Assert.Equal(0, draw.VertexOffset);
        Assert.Equal(new RectangleI(0, 0, 800, 600), draw.Scissor);
        Assert.Equal(GraphicsMath.CreateOrthographicProjection(800f, 600f), draw.Projection);

        var verts = backend.VertexUploads[0].Vertices;
        Assert.Equal(4, verts.Length);
        Assert.Equal(new TexturedVertex2D(10f, 20f, 0.25f, 0.5f, tint), verts[0]);
        Assert.Equal(new TexturedVertex2D(110f, 20f, 0.75f, 0.5f, tint), verts[1]);
        Assert.Equal(new TexturedVertex2D(110f, 70f, 0.75f, 0.75f, tint), verts[2]);
        Assert.Equal(new TexturedVertex2D(10f, 70f, 0.25f, 0.75f, tint), verts[3]);
    }

    [Fact]
    public void DrawTransformedQuadsPacksArbitraryCornersAndMergesIntoSingleBatch()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        var quadA = new Quad(
            new Vector2(10f, 20f),
            new Vector2(60f, 35f),
            new Vector2(45f, 90f),
            new Vector2(-5f, 75f));
        var uvsA = new RectangleF(0.1f, 0.2f, 0.5f, 0.25f);

        var quadB = new Quad(0f, 0f, 40f, 20f)
            * Matrix3x2Extensions.CreateLocalTransform(
                new Vector2(200f, 150f),
                new Vector2(2f, 1f),
                Vector2.Zero,
                45f,
                new Vector2(20f, 10f));

        renderer.BeginFrame();
        renderer.DrawQuad(renderer.WhitePixel, quadA, uvsA, Color4.CYAN);
        renderer.DrawQuad(renderer.WhitePixel, quadB, Color4.YELLOW);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(300f, 100f, 20f, 10f), Color4.WHITE);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(3, renderer.LastFrameQuadCount);
        Assert.Single(backend.DrawCalls);
        Assert.Equal(18u, backend.DrawCalls[0].NumIndices);

        var verts = backend.VertexUploads[0].Vertices;
        Assert.Equal(12, verts.Length);

        Assert.Equal(new TexturedVertex2D(quadA.TopLeft, new Vector2(0.1f, 0.2f), Color4.CYAN), verts[0]);
        Assert.Equal(new TexturedVertex2D(quadA.TopRight, new Vector2(0.6f, 0.2f), Color4.CYAN), verts[1]);
        Assert.Equal(new TexturedVertex2D(quadA.BottomRight, new Vector2(0.6f, 0.45f), Color4.CYAN), verts[2]);
        Assert.Equal(new TexturedVertex2D(quadA.BottomLeft, new Vector2(0.1f, 0.45f), Color4.CYAN), verts[3]);

        Assert.Equal(new TexturedVertex2D(quadB.TopLeft, new Vector2(0f, 0f), Color4.YELLOW), verts[4]);
        Assert.Equal(new TexturedVertex2D(quadB.TopRight, new Vector2(1f, 0f), Color4.YELLOW), verts[5]);
        Assert.Equal(new TexturedVertex2D(quadB.BottomRight, new Vector2(1f, 1f), Color4.YELLOW), verts[6]);
        Assert.Equal(new TexturedVertex2D(quadB.BottomLeft, new Vector2(0f, 1f), Color4.YELLOW), verts[7]);
    }

    [Fact]
    public void DrawQuadWithColorInfoEmitsDistinctPerCornerColorsAndBatchesWithUniformQuads()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        var gradient = new ColorInfo(Color4.RED, Color4.GREEN, Color4.BLUE, Color4.YELLOW);
        var uniformRect = new RectangleF(0f, 0f, 20f, 10f);
        var gradientRect = new RectangleF(30f, 40f, 50f, 60f);

        renderer.BeginFrame();
        renderer.DrawQuad(renderer.WhitePixel, uniformRect, Color4.WHITE);
        renderer.DrawQuad(renderer.WhitePixel, gradientRect, in gradient);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(2, renderer.LastFrameQuadCount);
        Assert.Single(backend.DrawCalls);
        Assert.Equal(12u, backend.DrawCalls[0].NumIndices);

        var verts = backend.VertexUploads[0].Vertices;
        Assert.Equal(8, verts.Length);

        Assert.Equal(Color4.WHITE, verts[0].Color);
        Assert.Equal(Color4.WHITE, verts[3].Color);

        Assert.Equal(new TexturedVertex2D(30f, 40f, 0f, 0f, Color4.RED), verts[4]);
        Assert.Equal(new TexturedVertex2D(80f, 40f, 1f, 0f, Color4.GREEN), verts[5]);
        Assert.Equal(new TexturedVertex2D(80f, 100f, 1f, 1f, Color4.BLUE), verts[6]);
        Assert.Equal(new TexturedVertex2D(30f, 100f, 0f, 1f, Color4.YELLOW), verts[7]);
    }

    [Fact]
    public void DrawMsdfQuadWithColorInfoEmitsDistinctPerCornerColorsInSingleBatch()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var atlas = renderer.CreateTexture(64, 64);
        atlas.SetData(new byte[64 * 64 * 4]);
        var msdf = new MsdfRenderParameters(4f, 64, 64);
        var gradient = ColorInfo.HorizontalGradient(Color4.CYAN, Color4.MAGENTA);

        renderer.BeginFrame();
        renderer.DrawMsdfQuad(atlas, new RectangleF(0f, 0f, 16f, 16f), new RectangleF(0f, 0f, 0.5f, 0.5f), Color4.WHITE, in msdf);
        renderer.DrawMsdfQuad(atlas, new RectangleF(16f, 0f, 16f, 16f), new RectangleF(0.5f, 0f, 0.5f, 0.5f), in gradient, in msdf);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(2, renderer.LastFrameQuadCount);

        var verts = backend.VertexUploads[0].Vertices;
        Assert.Equal(8, verts.Length);
        Assert.Equal(Color4.CYAN, verts[4].Color);
        Assert.Equal(Color4.MAGENTA, verts[5].Color);
        Assert.Equal(Color4.MAGENTA, verts[6].Color);
        Assert.Equal(Color4.CYAN, verts[7].Color);
    }

    [Fact]
    public void AutomaticFlushingSplitsAcrossCapacityAndStateChangesWithBufferCycling()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 640,
            PixelHeight = 480,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance, maxQuadsPerBatch: 2);
        renderer.Initialize(new nint(0x2000));

        using var texA = renderer.CreateTexture(4, 4);
        using var texB = renderer.CreateTexture(4, 4);
        texA.SetData(new byte[4 * 4 * 4]);
        texB.SetData(new byte[4 * 4 * 4]);

        var customProjection = Matrix4x4.CreateScale(2f);

        renderer.BeginFrame();
        renderer.Clear(Color4.BLUE);

        // Batch 1 & 2: 3 quads on texA exceed capacity=2 -> flush 2 quads, keep 1 queued, then texture switch flushes remaining 1
        renderer.DrawQuad(texA, new RectangleF(0f, 0f, 10f, 10f), Color4.WHITE);
        renderer.DrawQuad(texA, new RectangleF(10f, 0f, 10f, 10f), Color4.WHITE);
        renderer.DrawQuad(texA, new RectangleF(20f, 0f, 10f, 10f), Color4.WHITE);

        // Texture change -> flushes batch 2 (1 quad) -> batch 3 starts on texB
        renderer.DrawQuad(texB, new RectangleF(30f, 0f, 10f, 10f), Color4.RED);

        // Sampler change -> flushes batch 3
        renderer.SetSampler(TextureSamplerParameters.NEAREST_REPEAT);
        renderer.DrawQuad(texB, new RectangleF(40f, 0f, 10f, 10f), Color4.GREEN);

        // Blending change -> flushes batch 4
        renderer.SetBlending(BlendingParameters.ADDITIVE);
        renderer.DrawQuad(texB, new RectangleF(50f, 0f, 10f, 10f), Color4.YELLOW);

        // Scissor change -> flushes batch 5
        renderer.SetScissor(new RectangleI(10, 20, 100, 80));
        renderer.DrawQuad(texB, new RectangleF(60f, 0f, 10f, 10f), Color4.CYAN);

        // Projection change -> flushes batch 6 -> batch 7 flushed at EndFrame
        renderer.SetProjection(customProjection);
        renderer.DrawQuad(texB, new RectangleF(70f, 0f, 10f, 10f), Color4.WHITE);

        renderer.EndFrame();

        Assert.Equal(7, renderer.LastFrameDrawCallCount);
        Assert.Equal(8, renderer.LastFrameQuadCount);
        Assert.Equal(7, backend.DrawCalls.Count);
        Assert.Equal(7, backend.VertexUploads.Count);

        // Every dynamic upload must cycle both the transfer buffer and destination vertex buffer.
        Assert.All(backend.VertexMapCycleFlags, cycled => Assert.True(cycled));
        Assert.All(backend.VertexUploads, upload => Assert.True(upload.Cycled));

        // First render pass clears the color target; subsequent passes in the same frame preserve content (LoadOp.Load).
        Assert.Equal(Color4.BLUE, backend.RenderPassClearColors[0]);
        Assert.All(backend.RenderPassClearColors.Skip(1), clear => Assert.Null(clear));

        Assert.Equal(12u, backend.DrawCalls[0].NumIndices);
        Assert.Equal(6u, backend.DrawCalls[1].NumIndices);
        Assert.Equal(customProjection, backend.DrawCalls[^1].Projection);
        Assert.Equal(new RectangleI(10, 20, 100, 80), backend.DrawCalls[^1].Scissor);

        // Consecutive frame also starts cleanly with reset defaults and LoadOp.Clear on pass 0.
        backend.DrawCalls.Clear();
        backend.RenderPassClearColors.Clear();

        renderer.BeginFrame();
        renderer.Clear(Color4.RED);
        renderer.DrawQuad(texA, new RectangleF(0f, 0f, 8f, 8f), Color4.WHITE);
        renderer.EndFrame();

        Assert.Single(backend.DrawCalls);
        Assert.Equal(Color4.RED, backend.RenderPassClearColors[0]);
        Assert.Equal(BlendingParameters.ALPHA, renderer.QuadBatcher!.CurrentBlending);
        Assert.Equal(TextureSamplerParameters.LINEAR_CLAMP, renderer.QuadBatcher.CurrentSampler);
        Assert.Equal(GraphicsMath.CreateOrthographicProjection(640f, 480f), backend.DrawCalls[0].Projection);
        Assert.Equal(new RectangleI(0, 0, 640, 480), backend.DrawCalls[0].Scissor);
    }

    [Fact]
    public void ScissorRectangleClampsToViewportBoundsAndSkipsDrawsOutsideViewport()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 640,
            PixelHeight = 480,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        renderer.BeginFrame();

        renderer.SetScissor(new RectangleI(-20, -10, 200, 150));
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(0f, 0f, 50f, 50f), Color4.WHITE);

        renderer.SetScissor(new RectangleI(580, 440, 200, 200));
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(580f, 440f, 20f, 20f), Color4.WHITE);

        // Completely outside viewport: skipped with zero draw calls
        renderer.SetScissor(new RectangleI(700, 500, 50, 50));
        Assert.True(renderer.QuadBatcher!.EffectiveScissor.IsEmpty);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(700f, 500f, 10f, 10f), Color4.WHITE);

        // Restore full viewport scissor
        renderer.SetScissor(null);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(0f, 0f, 10f, 10f), Color4.WHITE);

        renderer.EndFrame();

        Assert.Equal(3, renderer.LastFrameDrawCallCount);
        Assert.Equal(3, renderer.LastFrameQuadCount);
        Assert.Equal(new RectangleI(0, 0, 180, 140), backend.DrawCalls[0].Scissor);
        Assert.Equal(new RectangleI(580, 440, 60, 40), backend.DrawCalls[1].Scissor);
        Assert.Equal(new RectangleI(0, 0, 640, 480), backend.DrawCalls[2].Scissor);
    }

    [Fact]
    public void DisposeReleasesBuffersAndRejectsSubsequentCalls()
    {
        var backend = new BatcherRecordingBackend();
        using var pipelines = new GpuPipelineCache(backend, fake_device, GpuShaderFormats.SpirV);
        using var samplers = new GpuSamplerCache(backend, fake_device);
        var batcher = new GpuQuadBatcher(backend, fake_device, pipelines, samplers, color_format, maxQuadsPerBatch: 4);

        Assert.NotEmpty(backend.LiveBuffers);
        Assert.NotEmpty(backend.LiveTransferBuffers);

        batcher.Dispose();
        batcher.Dispose();

        Assert.Empty(backend.LiveBuffers);
        Assert.Empty(backend.LiveTransferBuffers);

        Assert.Throws<ObjectDisposedException>(() => batcher.SetBlending(BlendingParameters.NONE));
        Assert.Throws<ObjectDisposedException>(() => batcher.SetSampler(TextureSamplerParameters.NEAREST_CLAMP));
        Assert.Throws<ObjectDisposedException>(() => batcher.SetScissor(null));
        Assert.Throws<ObjectDisposedException>(() => batcher.SetProjection(null));
    }

    [Fact]
    public void DrawMsdfQuadBatchesConsecutiveGlyphsAcrossSizesAndPushesFragmentUniformOnce()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var atlas = renderer.CreateTexture(512, 256);
        atlas.SetData(new byte[512 * 256 * 4]);

        var msdfParams = new MsdfRenderParameters(distanceRange: 4f, atlasWidth: 512, atlasHeight: 256, distanceBias: 0.02f);
        var rotatedQuad = new Quad(0f, 0f, 48f, 48f)
            * Matrix3x2Extensions.CreateLocalTransform(
                new Vector2(200f, 120f),
                Vector2.One,
                Vector2.Zero,
                30f,
                new Vector2(24f, 24f));

        renderer.BeginFrame();
        renderer.DrawMsdfQuad(atlas, new RectangleF(10f, 20f, 12f, 16f), new RectangleF(0f, 0f, 0.25f, 0.25f), Color4.WHITE, in msdfParams);
        renderer.DrawMsdfQuad(atlas, new RectangleF(30f, 20f, 64f, 80f), new RectangleF(0.25f, 0f, 0.25f, 0.25f), Color4.YELLOW, in msdfParams);
        renderer.DrawMsdfQuad(atlas, rotatedQuad, new RectangleF(0.5f, 0.5f, 0.25f, 0.25f), Color4.CYAN, in msdfParams);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(3, renderer.LastFrameQuadCount);
        Assert.Single(backend.DrawCalls);
        Assert.Equal(18u, backend.DrawCalls[0].NumIndices);

        Assert.Single(backend.FragmentUniformPushes);
        Assert.Equal(0u, backend.FragmentUniformPushes[0].SlotIndex);
        Assert.Equal(new Vector2(4f / 512f, 4f / 256f), backend.FragmentUniformPushes[0].Uniform.UnitRange);
        Assert.Equal(0.02f, backend.FragmentUniformPushes[0].Uniform.DistanceBias);
        Assert.Equal(0f, backend.FragmentUniformPushes[0].Uniform.Reserved);

        var verts = backend.VertexUploads[0].Vertices;
        Assert.Equal(12, verts.Length);
        Assert.Equal(new TexturedVertex2D(10f, 20f, 0f, 0f, Color4.WHITE), verts[0]);
        Assert.Equal(new TexturedVertex2D(22f, 36f, 0.25f, 0.25f, Color4.WHITE), verts[2]);
        Assert.Equal(new TexturedVertex2D(rotatedQuad.TopLeft, new Vector2(0.5f, 0.5f), Color4.CYAN), verts[8]);
    }

    [Fact]
    public void DrawMsdfQuadAndDrawQuadFlushOnShaderModeParameterAndTextureTransitions()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 640,
            PixelHeight = 480,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var atlasA = renderer.CreateTexture(256, 256);
        using var atlasB = renderer.CreateTexture(256, 256);
        atlasA.SetData(new byte[256 * 256 * 4]);
        atlasB.SetData(new byte[256 * 256 * 4]);

        var paramsA = new MsdfRenderParameters(4f, 256, 256);
        var paramsB = new MsdfRenderParameters(6f, 256, 256, distanceBias: -0.05f);
        var uvs = new RectangleF(0f, 0f, 0.5f, 0.5f);

        renderer.BeginFrame();

        // Batch 1: Sprite2D on atlasA (1 quad) -> no fragment uniform push
        renderer.DrawQuad(atlasA, new RectangleF(0f, 0f, 20f, 20f), uvs, Color4.WHITE);

        // Batch 2: MsdfText2D on atlasA with paramsA (2 quads coalesced)
        renderer.DrawMsdfQuad(atlasA, new RectangleF(20f, 0f, 20f, 20f), uvs, Color4.WHITE, in paramsA);
        renderer.DrawMsdfQuad(atlasA, new RectangleF(40f, 0f, 40f, 40f), uvs, Color4.CYAN, in paramsA);

        // Batch 3: MsdfText2D on atlasA with paramsB (flushes due to parameter change)
        renderer.DrawMsdfQuad(atlasA, new RectangleF(80f, 0f, 20f, 20f), uvs, Color4.RED, in paramsB);

        // Batch 4: MsdfText2D on atlasB with paramsB (flushes due to texture change)
        renderer.DrawMsdfQuad(atlasB, new RectangleF(100f, 0f, 20f, 20f), uvs, Color4.GREEN, in paramsB);

        // Batch 5: Back to Sprite2D on atlasB (flushes due to shader mode change, no fragment uniform push)
        renderer.DrawQuad(atlasB, new RectangleF(120f, 0f, 20f, 20f), uvs, Color4.YELLOW);

        renderer.EndFrame();

        Assert.Equal(5, renderer.LastFrameDrawCallCount);
        Assert.Equal(6, renderer.LastFrameQuadCount);
        Assert.Equal(5, backend.DrawCalls.Count);

        // Sprite2D batches must not push MSDF fragment uniforms; only the 3 MSDF batches push them.
        Assert.Equal(3, backend.FragmentUniformPushes.Count);
        Assert.Equal(paramsA.ToFragmentUniform(), backend.FragmentUniformPushes[0].Uniform);
        Assert.Equal(paramsB.ToFragmentUniform(), backend.FragmentUniformPushes[1].Uniform);
        Assert.Equal(paramsB.ToFragmentUniform(), backend.FragmentUniformPushes[2].Uniform);

        // Batch 1 & 5 share the Sprite2D pipeline; Batches 2, 3, 4 share the MsdfText2D pipeline.
        var spritePipeline = backend.DrawCalls[0].Pipeline;
        var msdfPipeline = backend.DrawCalls[1].Pipeline;
        Assert.NotEqual(spritePipeline, msdfPipeline);
        Assert.Equal(msdfPipeline, backend.DrawCalls[2].Pipeline);
        Assert.Equal(msdfPipeline, backend.DrawCalls[3].Pipeline);
        Assert.Equal(spritePipeline, backend.DrawCalls[4].Pipeline);

        Assert.Equal(6u, backend.DrawCalls[0].NumIndices);
        Assert.Equal(12u, backend.DrawCalls[1].NumIndices);
        Assert.Equal(6u, backend.DrawCalls[2].NumIndices);
        Assert.Equal(6u, backend.DrawCalls[3].NumIndices);
        Assert.Equal(6u, backend.DrawCalls[4].NumIndices);

        // Next frame resets shader mode back to Sprite2D cleanly.
        renderer.BeginFrame();
        Assert.Equal(QuadShaderMode.Sprite2D, renderer.QuadBatcher!.CurrentShaderMode);
        Assert.Equal(default, renderer.QuadBatcher.CurrentMsdfParameters);
        renderer.EndFrame();
    }

    [Fact]
    public void DrawMsdfQuadRejectsDefaultParametersAndDisposedTexturesOnGpuAndNullRenderers()
    {
        MsdfRenderParameters invalidParams = default;
        var validParams = new MsdfRenderParameters(4f, 64, 64);
        var rect = new RectangleF(0f, 0f, 16f, 16f);
        var uvs = new RectangleF(0f, 0f, 1f, 1f);

        var backend = new BatcherRecordingBackend();
        using var gpuRenderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        gpuRenderer.Initialize(new nint(0x2000));
        var gpuTex = gpuRenderer.CreateTexture(64, 64);

        gpuRenderer.BeginFrame();
        Assert.Throws<ArgumentException>(() => gpuRenderer.DrawMsdfQuad(gpuTex, rect, uvs, Color4.WHITE, in invalidParams));
        gpuTex.Dispose();
        Assert.Throws<ObjectDisposedException>(() => gpuRenderer.DrawMsdfQuad(gpuTex, rect, uvs, Color4.WHITE, in validParams));
        gpuRenderer.EndFrame();

        using var nullRenderer = new NullRenderer(320, 240);
        var nullTex = nullRenderer.CreateTexture(64, 64);

        nullRenderer.BeginFrame();
        Assert.Throws<ArgumentException>(() => nullRenderer.DrawMsdfQuad(nullTex, rect, uvs, Color4.WHITE, in invalidParams));
        Assert.Throws<ArgumentException>(() => nullRenderer.DrawMsdfQuad(gpuTex, rect, uvs, Color4.WHITE, in validParams));
        nullTex.Dispose();
        Assert.Throws<ObjectDisposedException>(() => nullRenderer.DrawMsdfQuad(nullTex, rect, uvs, Color4.WHITE, in validParams));
        nullRenderer.EndFrame();
    }

    [Fact]
    public void NullRendererDrawMsdfQuadMatchesBatchCoalescingAndTelemetry()
    {
        using var renderer = new NullRenderer(640, 480);
        using var atlasA = renderer.CreateTexture(256, 256);
        using var atlasB = renderer.CreateTexture(256, 256);

        var paramsA = new MsdfRenderParameters(4f, 256, 256);
        var paramsB = new MsdfRenderParameters(8f, 256, 256);
        var rect = new RectangleF(0f, 0f, 16f, 16f);
        var uvs = new RectangleF(0f, 0f, 0.5f, 0.5f);

        renderer.BeginFrame();
        renderer.DrawQuad(atlasA, rect, uvs, Color4.WHITE);
        renderer.DrawMsdfQuad(atlasA, rect, uvs, Color4.WHITE, in paramsA);
        renderer.DrawMsdfQuad(atlasA, Quad.FromRectangle(rect), uvs, Color4.CYAN, in paramsA);
        renderer.DrawMsdfQuad(atlasA, rect, uvs, Color4.RED, in paramsB);
        renderer.DrawMsdfQuad(atlasB, rect, uvs, Color4.GREEN, in paramsB);
        renderer.DrawQuad(atlasB, rect, uvs, Color4.YELLOW);

        // Clipped by empty scissor -> must not add quads or draw calls.
        renderer.SetScissor(new RectangleI(900, 900, 10, 10));
        renderer.DrawMsdfQuad(atlasB, rect, uvs, Color4.WHITE, in paramsB);
        renderer.EndFrame();

        Assert.Equal(5, renderer.LastFrameDrawCallCount);
        Assert.Equal(6, renderer.LastFrameQuadCount);
    }

    [Fact]
    public void DrawMsdfQuadQueuingAllocatesZeroHeapBytes()
    {
        var backend = new BatcherRecordingBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var atlas = renderer.CreateTexture(256, 256);
        var msdfParams = new MsdfRenderParameters(4f, 256, 256);
        var quad = Quad.FromRectangle(new RectangleF(10f, 10f, 24f, 24f));
        var uvs = new RectangleF(0f, 0f, 0.25f, 0.25f);

        // Warm up caches and JIT.
        renderer.BeginFrame();
        renderer.DrawMsdfQuad(atlas, quad, uvs, Color4.WHITE, in msdfParams);
        renderer.EndFrame();

        renderer.BeginFrame();
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 128; i++)
            renderer.DrawMsdfQuad(atlas, quad, uvs, Color4.WHITE, in msdfParams);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        renderer.EndFrame();

        Assert.Equal(0, allocated);
        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(128, renderer.LastFrameQuadCount);
    }

    [Fact]
    public void PushMaskingBatchesChildrenIntoSingleMaskedDrawCallAndSupportsNestedMasksUpToEight()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        var outerMask = new MaskingParameters(Matrix3x2.Identity, new Vector2(200f, 100f), new CornerRadius(16f), smoothness: 1f);
        var innerMask = new MaskingParameters(Matrix3x2.CreateTranslation(-20f, -10f), new Vector2(80f, 60f), CornerRadius.Top(10f), smoothness: 1.5f);

        renderer.BeginFrame();
        // Batch 1: unmasked fast path (0 fragment uniform pushes).
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(0f, 0f, 20f, 20f), Color4.WHITE);

        // Batch 2: 2 children inside outerMask batch together into 1 draw call with 1 MaskStack uniform at slot 0.
        renderer.PushMasking(in outerMask);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(10f, 10f, 40f, 40f), Color4.RED);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(60f, 10f, 40f, 40f), Color4.GREEN);

        // Batch 3: nested innerMask pushes MaskCount = 2 at slot 0.
        renderer.PushMasking(in innerMask);
        renderer.DrawQuad(renderer.WhitePixel, new RectangleF(20f, 15f, 30f, 30f), Color4.BLUE);
        renderer.PopMasking();
        renderer.PopMasking();
        renderer.EndFrame();

        Assert.Equal(3, renderer.LastFrameDrawCallCount);
        Assert.Equal(4, renderer.LastFrameQuadCount);
        Assert.Equal(2, backend.RawFragmentUniformPushes.Count);

        // Batch 2 pushed 1 mask (528 bytes) at slot 0.
        Assert.Equal(0u, backend.RawFragmentUniformPushes[0].SlotIndex);
        Assert.Equal(Unsafe.SizeOf<GpuMaskStackUniform>(), backend.RawFragmentUniformPushes[0].Bytes.Length);
        var maskUniform1 = MemoryMarshal.Read<GpuMaskStackUniform>(backend.RawFragmentUniformPushes[0].Bytes);
        Assert.Equal(1f, maskUniform1.MaskMeta.X);

        // Batch 3 pushed 2 nested masks at slot 0.
        Assert.Equal(0u, backend.RawFragmentUniformPushes[1].SlotIndex);
        var maskUniform2 = MemoryMarshal.Read<GpuMaskStackUniform>(backend.RawFragmentUniformPushes[1].Bytes);
        Assert.Equal(2f, maskUniform2.MaskMeta.X);
        Assert.Equal(16f, maskUniform2.Masks[0].Radii.X);
        Assert.Equal(10f, maskUniform2.Masks[1].Radii.X); // TopRight
        Assert.Equal(0f, maskUniform2.Masks[1].Radii.Y);  // BottomRight
    }

    [Fact]
    public void DrawRoundedRectAndBorderPushShapeAndMaskUniformsWithoutRequiringTextureBinding()
    {
        var backend = new BatcherRecordingBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        var fillColor = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE);
        var borderColor = ColorInfo.VerticalGradient(Color4.WHITE, Color4.CYAN);
        var rectParams = new RoundedRectParameters(
            Matrix3x2.Identity,
            new Vector2(120f, 40f),
            new CornerRadius(20f),
            borderThickness: 2f,
            borderColor: Color4.YELLOW,
            smoothness: 1f);
        var borderParams = new RoundedRectParameters(
            Matrix3x2.Identity,
            new Vector2(120f, 40f),
            new CornerRadius(20f),
            borderThickness: 3f,
            borderColor: Color4.TRANSPARENT,
            smoothness: 1f);

        renderer.BeginFrame();
        // Rounded shape as very first draw in frame (currentTextureHandle == 0) must succeed cleanly.
        renderer.DrawRoundedRect(new RectangleF(0f, 0f, 120f, 40f), in fillColor, in rectParams);
        renderer.DrawRoundedBorder(new RectangleF(0f, 0f, 120f, 40f), in borderColor, in borderParams);
        renderer.EndFrame();

        Assert.Equal(2, renderer.LastFrameDrawCallCount);
        Assert.Equal(2, renderer.LastFrameQuadCount);
        Assert.Equal(0, backend.BindFragmentSamplerCount);
        Assert.Equal(4, backend.RawFragmentUniformPushes.Count);

        // Draw 1: slot 0 = RoundedShapeParams (Mode=0 FillAndBorder), slot 1 = MaskStackParams (MaskCount=0).
        var shape1 = MemoryMarshal.Read<GpuRoundedShapeUniform>(backend.RawFragmentUniformPushes[0].Bytes);
        Assert.Equal(0f, shape1.Mode);
        Assert.Equal(2f, shape1.BorderThickness);
        Assert.Equal(Color4.YELLOW.ToVector4(), shape1.BorderColor);
        Assert.Equal(1u, backend.RawFragmentUniformPushes[1].SlotIndex);

        // Draw 2: slot 0 = RoundedShapeParams (Mode=1 BorderOnly), slot 1 = MaskStackParams.
        var shape2 = MemoryMarshal.Read<GpuRoundedShapeUniform>(backend.RawFragmentUniformPushes[2].Bytes);
        Assert.Equal(1f, shape2.Mode);
        Assert.Equal(3f, shape2.BorderThickness);
        Assert.Equal(Vector4.Zero, shape2.BorderColor);
    }

    [Fact]
    public void MaskedMsdfAndRoundedShapeQueuingAllocatesZeroHeapBytes()
    {
        var backend = new NoOpGpuBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        using var atlas = renderer.CreateTexture(64, 64);
        var msdf = new MsdfRenderParameters(4f, 64, 64);
        var mask = new MaskingParameters(Matrix3x2.Identity, new Vector2(200f, 200f), new CornerRadius(12f));
        var shape = new RoundedRectParameters(Matrix3x2.Identity, new Vector2(100f, 40f), new CornerRadius(8f), 2f, Color4.WHITE);
        var fill = ColorInfo.SingleColor(Color4.BLUE);
        var quad = Quad.FromRectangle(new RectangleF(0f, 0f, 100f, 40f));
        var uvs = new RectangleF(0f, 0f, 1f, 1f);

        // Warm up JIT and pipeline cache.
        var shadowEffect = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.5f),
            Radius = 12f,
            Offset = new Vector2(0f, 4f),
            Hollow = true,
        };
        renderer.BeginFrame();
        renderer.PushMasking(in mask);
        renderer.DrawEdgeEffect(quad, Matrix3x2.Identity, new Vector2(100f, 40f), new CornerRadius(8f), in shadowEffect);
        renderer.DrawMsdfQuad(atlas, quad, uvs, Color4.WHITE, in msdf);
        renderer.DrawRoundedRect(quad, in fill, in shape);
        renderer.PopMasking();
        renderer.EndFrame();

        renderer.BeginFrame();
        var before = GC.GetAllocatedBytesForCurrentThread();
        renderer.PushMasking(in mask);
        renderer.DrawEdgeEffect(quad, Matrix3x2.Identity, new Vector2(100f, 40f), new CornerRadius(8f), in shadowEffect);
        for (var i = 0; i < 32; i++)
            renderer.DrawMsdfQuad(atlas, quad, uvs, Color4.WHITE, in msdf);
        renderer.DrawRoundedRect(quad, in fill, in shape);
        renderer.PopMasking();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        renderer.EndFrame();

        Assert.Equal(0, allocated);
        Assert.Equal(3, renderer.LastFrameDrawCallCount);
        Assert.Equal(34, renderer.LastFrameQuadCount);
    }

    [Fact]
    public void DrawEdgeEffectPushesUniformWithoutSamplerAndSkipsDisabledEffects()
    {
        var backend = new BatcherRecordingBackend();
        using var renderer = new SdlGpuRenderer(backend, NullLogger.Instance);
        renderer.Initialize(new nint(0x2000));

        var shadow = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.5f),
            Radius = 16f,
            Offset = new Vector2(2f, 5f),
            Hollow = true,
        };
        var disabled = EdgeEffectParameters.NONE;

        renderer.BeginFrame();
        renderer.DrawEdgeEffect(new RectangleF(-16f, -16f, 132f, 72f), Matrix3x2.Identity, new Vector2(100f, 40f), new CornerRadius(12f), in disabled);
        renderer.DrawEdgeEffect(new RectangleF(-16f, -16f, 132f, 72f), Matrix3x2.Identity, new Vector2(100f, 40f), new CornerRadius(12f), in shadow);
        renderer.EndFrame();

        Assert.Equal(1, renderer.LastFrameDrawCallCount);
        Assert.Equal(1, renderer.LastFrameQuadCount);
        Assert.Equal(0, backend.BindFragmentSamplerCount);
        Assert.Equal(2, backend.RawFragmentUniformPushes.Count);
        Assert.Equal(0u, backend.RawFragmentUniformPushes[0].SlotIndex);
        Assert.Equal(1u, backend.RawFragmentUniformPushes[1].SlotIndex);

        var edgeUniform = MemoryMarshal.Read<GpuEdgeEffectUniform>(backend.RawFragmentUniformPushes[0].Bytes);
        Assert.Equal(new Vector4(12f, 12f, 12f, 12f), edgeUniform.EffectRadii);
        Assert.Equal(new Vector4(2f, 5f, 16f, 1f), edgeUniform.OffsetAndParams);
        Assert.Equal(new Vector4(1f, 0f, 0f, 0f), edgeUniform.Flags);
    }

    private sealed class NoOpGpuBackend : StubGpuBackend;

    private sealed class BatcherRecordingBackend : StubGpuBackend
    {
        private readonly Dictionary<nint, byte[]> mappedBytes = [];
        private readonly Dictionary<nint, GpuBufferUsage> bufferUsages = [];
        private readonly Dictionary<nint, bool> lastMapCycleByTransferBuffer = [];
        private nint activePipeline;
        private Matrix4x4 activeProjection = Matrix4x4.Identity;
        private RectangleI activeScissor;

        public List<nint> CreatedVertexBuffers { get; } = [];
        public List<nint> CreatedIndexBuffers { get; } = [];
        public HashSet<nint> LiveBuffers { get; } = [];
        public HashSet<nint> LiveTransferBuffers { get; } = [];
        public List<bool> VertexMapCycleFlags { get; } = [];
        public List<ushort[]> IndexUploads { get; } = [];
        public List<(bool Cycled, TexturedVertex2D[] Vertices)> VertexUploads { get; } = [];
        public List<Color4?> RenderPassClearColors { get; } = [];
        public List<(uint SlotIndex, GpuMsdfFragmentUniform Uniform)> FragmentUniformPushes { get; } = [];
        public List<(uint SlotIndex, byte[] Bytes)> RawFragmentUniformPushes { get; } = [];
        public int BindFragmentSamplerCount { get; private set; }
        public List<RecordedDrawCall> DrawCalls { get; } = [];
        public int ClearColorTargetCount { get; private set; }
        public Color4 LastClearColorTargetColor { get; private set; }

        public override nint CreateBuffer(nint device, GpuBufferUsage usage, uint sizeInBytes)
        {
            var handle = NextHandle();
            bufferUsages[handle] = usage;
            LiveBuffers.Add(handle);

            if ((usage & GpuBufferUsage.Vertex) != 0)
                CreatedVertexBuffers.Add(handle);

            if ((usage & GpuBufferUsage.Index) != 0)
                CreatedIndexBuffers.Add(handle);

            return handle;
        }

        public override void ReleaseBuffer(nint device, nint buffer)
        {
            LiveBuffers.Remove(buffer);
            bufferUsages.Remove(buffer);
        }

        public override nint CreateTransferBuffer(nint device, GpuTransferBufferUsage usage, uint sizeInBytes)
        {
            var handle = NextHandle();
            mappedBytes[handle] = new byte[sizeInBytes];
            LiveTransferBuffers.Add(handle);
            return handle;
        }

        public override void ReleaseTransferBuffer(nint device, nint transferBuffer)
        {
            LiveTransferBuffers.Remove(transferBuffer);
            mappedBytes.Remove(transferBuffer);
            lastMapCycleByTransferBuffer.Remove(transferBuffer);
        }

        public override nint MapTransferBuffer(nint device, nint transferBuffer, bool cycle)
        {
            lastMapCycleByTransferBuffer[transferBuffer] = cycle;
            return transferBuffer;
        }

        public override void CopyToMappedBuffer(nint mappedDestination, int byteOffset, byte[] source, int sourceOffset, int byteCount)
            => Buffer.BlockCopy(source, sourceOffset, mappedBytes[mappedDestination], byteOffset, byteCount);

        public override void UploadToBuffer(
            nint copyPass,
            nint transferBuffer,
            uint transferOffset,
            nint destinationBuffer,
            uint destinationOffset,
            uint sizeInBytes,
            bool cycle)
        {
            var raw = mappedBytes[transferBuffer].AsSpan((int)transferOffset, (int)sizeInBytes);

            if ((bufferUsages[destinationBuffer] & GpuBufferUsage.Index) != 0)
            {
                IndexUploads.Add(MemoryMarshal.Cast<byte, ushort>(raw).ToArray());
                return;
            }

            VertexMapCycleFlags.Add(lastMapCycleByTransferBuffer[transferBuffer]);
            VertexUploads.Add((cycle, MemoryMarshal.Cast<byte, TexturedVertex2D>(raw).ToArray()));
        }

        public override void ClearColorTarget(nint commandBuffer, nint colorTargetTexture, Color4 clearColor)
        {
            ClearColorTargetCount++;
            LastClearColorTargetColor = clearColor;
        }

        public override nint BeginRenderPass(nint commandBuffer, nint colorTargetTexture, Color4? clearColor)
        {
            RenderPassClearColors.Add(clearColor);
            return NextHandle();
        }

        public override void BindGraphicsPipeline(nint renderPass, nint pipeline) => activePipeline = pipeline;

        public override void SetScissor(nint renderPass, RectangleI scissor) => activeScissor = scissor;

        public override void BindFragmentSampler(nint renderPass, uint firstSlot, nint texture, nint sampler)
            => BindFragmentSamplerCount++;

        public override void PushVertexUniformData(nint commandBuffer, uint slotIndex, in Matrix4x4 matrix)
            => activeProjection = matrix;

        public override void PushFragmentUniformData(nint commandBuffer, uint slotIndex, ReadOnlySpan<byte> data)
        {
            RawFragmentUniformPushes.Add((slotIndex, data.ToArray()));

            if (data.Length == Unsafe.SizeOf<GpuMsdfFragmentUniform>())
                FragmentUniformPushes.Add((slotIndex, MemoryMarshal.Read<GpuMsdfFragmentUniform>(data)));
        }

        public override void DrawIndexedPrimitives(
            nint renderPass,
            uint numIndices,
            uint numInstances,
            uint firstIndex,
            int vertexOffset,
            uint firstInstance)
        {
            DrawCalls.Add(new RecordedDrawCall(
                activePipeline,
                numIndices,
                numInstances,
                firstIndex,
                vertexOffset,
                activeScissor,
                activeProjection));
        }

        public readonly record struct RecordedDrawCall(
            nint Pipeline,
            uint NumIndices,
            uint NumInstances,
            uint FirstIndex,
            int VertexOffset,
            RectangleI Scissor,
            Matrix4x4 Projection);
    }
}
