using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Tests.Scene;

public sealed class RoundedMaskingAndBorderTests
{
    [Fact]
    public void CompositeDrawableValidatesRoundingBorderAndSmoothnessProperties()
    {
        using var container = new Container { Size = new Vector2(100f, 60f) };

        Assert.Throws<ArgumentOutOfRangeException>(() => container.CornerRadius = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => container.CornerRadius = new CornerRadius(4f, float.NaN, 0f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => container.BorderThickness = -2f);
        Assert.Throws<ArgumentOutOfRangeException>(() => container.BorderThickness = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => container.MaskingSmoothness = -0.5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => container.MaskingSmoothness = float.NaN);

        var idBefore = container.InvalidationID;
        container.CornerRadius = 12f;
        Assert.True(container.InvalidationID > idBefore);

        var idAfterCorner = container.InvalidationID;
        container.CornerRadius = 12f;
        Assert.Equal(idAfterCorner, container.InvalidationID);

        container.BorderThickness = 2f;
        container.BorderColor = Color4.CYAN;
        container.MaskingSmoothness = 1.5f;
        Assert.Equal(2f, container.BorderThickness);
        Assert.Equal(ColorInfo.SingleColor(Color4.CYAN), container.BorderColor);
        Assert.Equal(1.5f, container.MaskingSmoothness);
    }

    [Fact]
    public void MaskedCompositeRejectsPositionalInputOutsideRoundedCornersAndPropagatesToChildren()
    {
        using var parent = new HitTestableContainer
        {
            Position = new Vector2(100f, 100f),
            Size = new Vector2(100f, 100f),
            Masking = true,
            CornerRadius = new CornerRadius(30f, 0f, 0f, 0f),
        };

        var child = new HitTestableBox
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };
        parent.Add(child);

        var queue = new List<Drawable>();

        // Outside the 30px rounded top-left arc at screen (102, 102) -> rejected for both parent and child.
        Assert.False(parent.ReceivePositionalInputAt(new Vector2(102f, 102f)));
        Assert.False(parent.BuildPositionalInputQueue(new Vector2(102f, 102f), queue));
        Assert.Empty(queue);

        // Inside the sharp top-right corner at screen (198, 102) -> accepted for both parent and child.
        Assert.True(parent.ReceivePositionalInputAt(new Vector2(198f, 102f)));
        Assert.True(parent.BuildPositionalInputQueue(new Vector2(198f, 102f), queue));
        Assert.Equal(2, queue.Count);
        Assert.Same(child, queue[0]);
        Assert.Same(parent, queue[1]);

        // Disabling Masking restores rectangular hit-testing.
        parent.Masking = false;
        Assert.True(parent.ReceivePositionalInputAt(new Vector2(102f, 102f)));
    }

    [Fact]
    public void CompositeDrawNodeUsesScissorOnlyFastPathForAxisAlignedRectanglesAndSdfForRoundedOrRotated()
    {
        using var renderer = new RecordingSdfRenderer();

        // 1. Axis-aligned rectangular mask: scissor only, zero PushMasking calls.
        using (var rectContainer = new Container
        {
            Size = new Vector2(100f, 80f),
            Masking = true,
            Child = new Box { RelativeSizeAxes = Axes.Both, Size = Vector2.One },
        })
        {
            var node = Assert.IsType<CompositeDrawNode>(rectContainer.GenerateDrawNodeSubtree(0));
            Assert.False(node.UsesAnalyticalMask);
            node.Draw(renderer);
            Assert.Equal(0, renderer.PushMaskCount);
            Assert.Equal(1, renderer.QuadDrawCount);
        }

        // 2. Rounded mask with opaque border: pushes SDF mask with outer-fringe inset + renders border after children.
        renderer.Reset();
        using (var roundedContainer = new Container
        {
            Size = new Vector2(120f, 60f),
            Masking = true,
            CornerRadius = 16f,
            BorderThickness = 4f,
            BorderColor = Color4.WHITE,
            Child = new Box { RelativeSizeAxes = Axes.Both, Size = Vector2.One, Color = Color4.RED },
        })
        {
            var node = Assert.IsType<CompositeDrawNode>(roundedContainer.GenerateDrawNodeSubtree(0));
            Assert.True(node.UsesAnalyticalMask);
            Assert.True(node.HasVisibleBorder);
            Assert.Equal(1f, node.AnalyticalMask.Inset, precision: 4);

            node.Draw(renderer);
            Assert.Equal(["PushMask", "Quad", "PopMask", "RoundedBorder"], renderer.Events);
        }

        // 3. Rotated unrounded masked container: pushes analytical SDF mask even when CornerRadius == 0.
        renderer.Reset();
        using (var rotatedContainer = new Container
        {
            Size = new Vector2(100f, 100f),
            Origin = Anchor.Centre,
            Position = new Vector2(200f, 200f),
            Rotation = 30f,
            Masking = true,
            Child = new Box { RelativeSizeAxes = Axes.Both, Size = Vector2.One },
        })
        {
            var node = Assert.IsType<CompositeDrawNode>(rotatedContainer.GenerateDrawNodeSubtree(0));
            Assert.True(node.UsesAnalyticalMask);
            node.Draw(renderer);
            Assert.Equal(["PushMask", "Quad", "PopMask"], renderer.Events);
        }
    }

    [Fact]
    public void CompositeBorderRendersEvenWhenEmptyOrWhenMaskingIsDisabled()
    {
        using var renderer = new RecordingSdfRenderer();

        // Empty container with border (pattern used by focus rings and borders) still renders its border.
        using (var emptyBorder = new Container
        {
            Size = new Vector2(140f, 36f),
            CornerRadius = 8f,
            BorderThickness = 2f,
            BorderColor = ColorInfo.HorizontalGradient(Color4.CYAN, Color4.MAGENTA),
        })
        {
            var node = Assert.IsType<CompositeDrawNode>(emptyBorder.GenerateDrawNodeSubtree(0));
            Assert.False(node.UsesAnalyticalMask);
            Assert.True(node.HasVisibleBorder);

            node.Draw(renderer);
            Assert.Equal(["RoundedBorder"], renderer.Events);
            Assert.Equal(ColorInfo.HorizontalGradient(Color4.CYAN, Color4.MAGENTA), renderer.LastBorderColor);
        }

        // Container with Masking = false + child + border draws child then border without masking.
        renderer.Reset();
        using (var unmaskedWithBorder = new Container
        {
            Size = new Vector2(100f, 100f),
            Masking = false,
            CornerRadius = 10f,
            BorderThickness = 2f,
            BorderColor = Color4.YELLOW,
            Child = new Box { Size = new Vector2(50f, 50f) },
        })
        {
            var node = Assert.IsType<CompositeDrawNode>(unmaskedWithBorder.GenerateDrawNodeSubtree(0));
            node.Draw(renderer);
            Assert.Equal(["Quad", "RoundedBorder"], renderer.Events);
        }
    }

    [Fact]
    public void RoundedBoxRendersSolidBorderInSingleDrawCallAndGradientBorderInTwoDrawCallsWithRoundedHitTesting()
    {
        using var renderer = new RecordingSdfRenderer();

        using var box = new RoundedBox
        {
            Position = new Vector2(50f, 50f),
            Size = new Vector2(100f, 100f),
            Color = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE),
            CornerRadius = 25f,
            BorderThickness = 3f,
            BorderColor = Color4.WHITE,
        };

        // Rounded hit-testing rejects outer corner at (51, 51) and accepts center (100, 100).
        Assert.False(box.ReceivePositionalInputAt(new Vector2(51f, 51f)));
        Assert.True(box.ReceivePositionalInputAt(new Vector2(100f, 100f)));

        // Solid border: 1 single DrawRoundedRect call.
        var node = box.GenerateDrawNodeSubtree(0);
        Assert.NotNull(node);
        node.Draw(renderer);
        Assert.Equal(["RoundedRect"], renderer.Events);
        Assert.Equal(3f, renderer.LastRectParameters.BorderThickness);
        Assert.Equal(Color4.WHITE, renderer.LastRectParameters.BorderColor);

        // Gradient border: 1 DrawRoundedRect (fill only) + 1 DrawRoundedBorder (gradient border).
        renderer.Reset();
        box.BorderColor = ColorInfo.VerticalGradient(Color4.CYAN, Color4.YELLOW);
        node = box.GenerateDrawNodeSubtree(0);
        Assert.NotNull(node);
        node.Draw(renderer);
        Assert.Equal(["RoundedRect", "RoundedBorder"], renderer.Events);
        Assert.Equal(0f, renderer.LastRectParameters.BorderThickness);
        Assert.Equal(3f, renderer.LastBorderParameters.BorderThickness);

        // Alpha fades solid border without tinting it by fill Color.
        renderer.Reset();
        box.BorderColor = Color4.WHITE;
        box.Alpha = 0.5f;
        node = box.GenerateDrawNodeSubtree(0);
        Assert.NotNull(node);
        node.Draw(renderer);
        Assert.Equal(["RoundedRect"], renderer.Events);
        Assert.Equal(Color4.WHITE.WithAlpha(0.5f), renderer.LastRectParameters.BorderColor);
    }

    private sealed class HitTestableContainer : Container
    {
        public override bool HandlePositionalInput => true;
    }

    private sealed class HitTestableBox : Box
    {
        public override bool HandlePositionalInput => true;
    }

    private sealed class RecordingSdfRenderer : IRenderer, IDisposable
    {
        private readonly DummyTexture whitePixel = new();

        public List<string> Events { get; } = [];
        public int PushMaskCount { get; private set; }
        public int QuadDrawCount { get; private set; }
        public ColorInfo LastBorderColor { get; private set; }
        public RoundedRectParameters LastRectParameters { get; private set; }
        public RoundedRectParameters LastBorderParameters { get; private set; }

        public Viewport Viewport => new(800, 600);
        public ITexture WhitePixel => whitePixel;
        public int LastFrameDrawCallCount => Events.Count;
        public int LastFrameQuadCount => QuadDrawCount;

        public void Reset()
        {
            Events.Clear();
            PushMaskCount = 0;
            QuadDrawCount = 0;
            LastBorderColor = default;
            LastRectParameters = default;
            LastBorderParameters = default;
        }

        public ITexture CreateTexture(int width, int height) => new DummyTexture();
        public void Clear(Color4 color) { }
        public void SetBlending(BlendingParameters blending) { }
        public void SetSampler(TextureSamplerParameters sampler) { }
        public void SetScissor(RectangleI? scissor) { }
        public void SetProjection(Matrix4x4? projection) { }

        public void PushMasking(in MaskingParameters masking)
        {
            PushMaskCount++;
            Events.Add("PushMask");
        }

        public void PopMasking() => Events.Add("PopMask");

        public void DrawQuad(ITexture texture, RectangleF destination, Color4 color) => recordQuad();
        public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color) => recordQuad();
        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color) => recordQuad();
        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color) => recordQuad();
        public void DrawQuad(ITexture texture, Quad destination, Color4 color) => recordQuad();
        public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color) => recordQuad();
        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color) => recordQuad();
        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color) => recordQuad();
        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters) => recordQuad();
        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters) => recordQuad();
        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters) => recordQuad();
        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters) => recordQuad();

        public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
            => DrawRoundedRect(Quad.FromRectangle(destination), in fillColor, in parameters);

        public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        {
            LastRectParameters = parameters;
            Events.Add("RoundedRect");
        }

        public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
            => DrawRoundedBorder(Quad.FromRectangle(destination), in borderColor, in parameters);

        public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        {
            LastBorderColor = borderColor;
            LastBorderParameters = parameters;
            Events.Add("RoundedBorder");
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
            => Events.Add("EdgeEffect");

        public void Dispose() => whitePixel.Dispose();

        private void recordQuad()
        {
            QuadDrawCount++;
            Events.Add("Quad");
        }

        private sealed class DummyTexture : ITexture
        {
            public int Width => 1;
            public int Height => 1;
            public void SetData(ReadOnlySpan<byte> rgba8Pixels) { }
            public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels) { }
            public void Dispose() { }
        }
    }
}
