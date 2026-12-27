using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Tests.Scene;

public sealed class CompositeEdgeEffectTests
{
    [Fact]
    public void EdgeEffectValidationAndInvalidationWorkCorrectly()
    {
        using var container = new Container
        {
            Size = new Vector2(100f, 60f),
        };

        Assert.Equal(EdgeEffectParameters.NONE, container.EdgeEffect);

        Assert.Throws<ArgumentOutOfRangeException>(() => container.EdgeEffect = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Radius = -5f,
        });

        Assert.Throws<ArgumentOutOfRangeException>(() => container.EdgeEffect = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Glow,
            Offset = new Vector2(float.NaN, 0f),
        });

        var beforeInvalidation = container.InvalidationID;
        var shadow = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.5f),
            Radius = 12f,
            Offset = new Vector2(0f, 4f),
        };

        container.EdgeEffect = shadow;
        Assert.True(container.InvalidationID > beforeInvalidation);

        var afterSet = container.InvalidationID;
        container.EdgeEffect = shadow;
        Assert.Equal(afterSet, container.InvalidationID);
    }

    [Fact]
    public void DisabledOrInvisibleEdgeEffectEmitsZeroDrawCalls()
    {
        using var renderer = new RecordingEdgeEffectRenderer();

        using var container = new Container
        {
            Size = new Vector2(100f, 60f),
            Child = new Box { RelativeSizeAxes = Axes.Both, Size = Vector2.One, Color = Color4.WHITE },
        };

        // Default EdgeEffectType.None -> no EdgeEffect draw call.
        var node = Assert.IsType<CompositeDrawNode>(container.GenerateDrawNodeSubtree(0));
        Assert.False(node.HasVisibleEdgeEffect);
        node.Draw(renderer);
        Assert.DoesNotContain("EdgeEffect", renderer.Events);

        // Radius = 0 -> no EdgeEffect draw call.
        renderer.Reset();
        container.EdgeEffect = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.6f),
            Radius = 0f,
        };
        node = Assert.IsType<CompositeDrawNode>(container.GenerateDrawNodeSubtree(0));
        Assert.False(node.HasVisibleEdgeEffect);
        node.Draw(renderer);
        Assert.DoesNotContain("EdgeEffect", renderer.Events);

        // Color.A = 0 -> no EdgeEffect draw call.
        renderer.Reset();
        container.EdgeEffect = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Glow,
            Color = Color4.CYAN.WithAlpha(0f),
            Radius = 16f,
        };
        node = Assert.IsType<CompositeDrawNode>(container.GenerateDrawNodeSubtree(0));
        Assert.False(node.HasVisibleEdgeEffect);
        node.Draw(renderer);
        Assert.DoesNotContain("EdgeEffect", renderer.Events);
    }

    [Fact]
    public void EdgeEffectDrawsBeforeChildrenAndBorderWithCorrectBlendingAndExpandedQuad()
    {
        using var renderer = new RecordingEdgeEffectRenderer();

        using var card = new Container
        {
            Position = new Vector2(100f, 50f),
            Size = new Vector2(120f, 80f),
            Masking = true,
            CornerRadius = new CornerRadius(16f, 8f, 16f, 4f),
            MaskingSmoothness = 1f,
            BorderThickness = 2f,
            BorderColor = Color4.WHITE,
            Alpha = 0.5f,
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Color = Color4.BLACK.WithAlpha(0.8f),
                Radius = 10f,
                Offset = new Vector2(3f, 6f),
                Hollow = true,
            },
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = Color4.BLUE,
            },
        };

        var node = Assert.IsType<CompositeDrawNode>(card.GenerateDrawNodeSubtree(0));
        Assert.True(node.HasVisibleEdgeEffect);
        Assert.Equal(card.EdgeEffect, node.EdgeEffect);
        // Effective alpha modulated by card.Alpha (0.8 * 0.5 = 0.4).
        Assert.Equal(0.4f, node.EffectiveEdgeEffect.Color.A, 4);

        node.Draw(renderer);

        // Pass order: EdgeEffect (outside own mask) -> PushMask -> Quad (child) -> PopMask -> RoundedBorder.
        Assert.Equal(["EdgeEffect", "PushMask", "Quad", "PopMask", "RoundedBorder"], renderer.Events);
        Assert.Equal(BlendingParameters.ALPHA, renderer.EdgeEffectBlending);
        Assert.Equal(card.CornerRadius, renderer.LastCornerRadius);
        Assert.Equal(new Vector2(120f, 80f), renderer.LastSize);

        // Quad is expanded by Radius (10) + Smoothness + 1 (2) = 12 around offset (3, 6) from (100, 50).
        var expectedTopLeft = new Vector2(100f + 3f - 12f, 50f + 6f - 12f);
        var expectedBottomRight = new Vector2(100f + 120f + 3f + 12f, 50f + 80f + 6f + 12f);
        Assert.Equal(expectedTopLeft.X, renderer.LastDestination.TopLeft.X, 3);
        Assert.Equal(expectedTopLeft.Y, renderer.LastDestination.TopLeft.Y, 3);
        Assert.Equal(expectedBottomRight.X, renderer.LastDestination.BottomRight.X, 3);
        Assert.Equal(expectedBottomRight.Y, renderer.LastDestination.BottomRight.Y, 3);

        // Switching to Glow uses BlendingParameters.ADDITIVE.
        renderer.Reset();
        card.EdgeEffect = card.EdgeEffect with { Type = EdgeEffectType.Glow, Color = Color4.CYAN };
        node = Assert.IsType<CompositeDrawNode>(card.GenerateDrawNodeSubtree(0));
        node.Draw(renderer);
        Assert.Equal(["EdgeEffect", "PushMask", "Quad", "PopMask", "RoundedBorder"], renderer.Events);
        Assert.Equal(BlendingParameters.ADDITIVE, renderer.EdgeEffectBlending);
    }

    [Fact]
    public void EmptyContainerStillRendersEdgeEffect()
    {
        using var renderer = new RecordingEdgeEffectRenderer();

        using var emptyContainer = new Container
        {
            Size = new Vector2(80f, 40f),
            CornerRadius = 12f,
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Glow,
                Color = Color4.MAGENTA,
                Radius = 8f,
            },
        };

        var node = Assert.IsType<CompositeDrawNode>(emptyContainer.GenerateDrawNodeSubtree(0));
        Assert.True(node.HasVisibleEdgeEffect);
        node.Draw(renderer);

        Assert.Equal(["EdgeEffect"], renderer.Events);
        Assert.Equal(BlendingParameters.ADDITIVE, renderer.EdgeEffectBlending);
    }

    private sealed class RecordingEdgeEffectRenderer : IRenderer, IDisposable
    {
        private readonly DummyTexture whitePixel = new();
        private BlendingParameters currentBlending = BlendingParameters.ALPHA;

        public List<string> Events { get; } = [];
        public BlendingParameters EdgeEffectBlending { get; private set; }
        public Quad LastDestination { get; private set; }
        public Vector2 LastSize { get; private set; }
        public CornerRadius LastCornerRadius { get; private set; }
        public EdgeEffectParameters LastParameters { get; private set; }

        public Viewport Viewport => new(0, 0, 800, 600);
        public ITexture WhitePixel => whitePixel;
        public int LastFrameDrawCallCount => 0;
        public int LastFrameQuadCount => 0;

        public void Reset()
        {
            Events.Clear();
            currentBlending = BlendingParameters.ALPHA;
            EdgeEffectBlending = default;
            LastDestination = default;
            LastSize = default;
            LastCornerRadius = default;
            LastParameters = default;
        }

        public ITexture CreateTexture(int width, int height) => new DummyTexture(width, height);
        public void Clear(Color4 color) { }
        public void SetBlending(BlendingParameters blending) => currentBlending = blending;
        public void SetSampler(TextureSamplerParameters sampler) { }
        public void SetScissor(RectangleI? scissor) { }
        public void PushMasking(in MaskingParameters masking) => Events.Add("PushMask");
        public void PopMasking() => Events.Add("PopMask");
        public void SetProjection(Matrix4x4? projection) { }
        public void DrawQuad(ITexture texture, RectangleF destination, Color4 color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, Quad destination, Color4 color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color) => Events.Add("Quad");
        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color) => Events.Add("Quad");
        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters) => Events.Add("Msdf");
        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters) => Events.Add("Msdf");
        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters) => Events.Add("Msdf");
        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters) => Events.Add("Msdf");
        public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters) => Events.Add("RoundedRect");
        public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters) => Events.Add("RoundedRect");
        public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters) => Events.Add("RoundedBorder");
        public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters) => Events.Add("RoundedBorder");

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
            EdgeEffectBlending = currentBlending;
            LastDestination = destination;
            LastSize = size;
            LastCornerRadius = cornerRadius;
            LastParameters = parameters;
            Events.Add("EdgeEffect");
        }

        public void Dispose() => whitePixel.Dispose();

        private sealed class DummyTexture(int width = 1, int height = 1) : ITexture
        {
            public int Width { get; } = width;
            public int Height { get; } = height;
            public bool IsDisposed { get; private set; }
            public void SetData(ReadOnlySpan<byte> rgbaPixels) { }
            public void SetData(RectangleI region, ReadOnlySpan<byte> rgbaPixels) { }
            public void Dispose() => IsDisposed = true;
        }
    }
}
