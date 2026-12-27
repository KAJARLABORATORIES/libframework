using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Tests.Scene;

[Collection("SDL")]
public sealed class SpriteTextTests
{
    private const string text_fixtures_prefix = "kajarlabs.Framework.Tests.Text.Fixtures";

    [Fact]
    public void SpriteTextResolvesBuiltInInterViaDiAndAutoSizesInContainer()
    {
        using var host = new HeadlessGameHost();
        using var game = new BuiltInInterSpriteTextGame();

        host.RunFrames(game, 5);

        Assert.True(game.Label.DrawSize.X > 0f);
        Assert.True(game.Label.DrawSize.Y > 0f);
        Assert.Equal(game.Label.TextBounds, game.Label.DrawSize);

        // Auto-sized container wraps SpriteText + 10px padding on every edge.
        Assert.Equal(game.Label.DrawSize + new Vector2(20f, 20f), game.Wrapper.DrawSize);

        // Built-in Inter is a single MSDF atlas => all 11 visual glyphs ("Hello World" minus space = 10) batch into 1 draw call.
        Assert.Equal(1, host.Renderer.LastFrameDrawCallCount);
        Assert.Equal(10, host.Renderer.LastFrameQuadCount);
    }

    [Fact]
    public void ExplicitFontStoreOverridesDiAndSupportsComputeDrawSizeModes()
    {
        using var nullRenderer = new NullRenderer(800, 600);
        using var fontCache = createFontCacheWithBuiltInInter(nullRenderer);

        var parent = new Container
        {
            AutoSizeAxes = Axes.Both,
        };

        var label = new SpriteText
        {
            FontStore = fontCache,
            Text = "Kajar",
            Font = FontUsage.DEFAULT.With(size: 24f),
        };

        parent.Add(label);

        var initialSize = label.DrawSize;
        Assert.True(initialSize.X > 0f && initialSize.Y > 0f);
        Assert.Equal(initialSize, parent.DrawSize);

        // Changing text invalidates layout and updates both SpriteText and auto-sized parent.
        label.Text = "Kajar Framework";
        Assert.True(label.DrawSize.X > initialSize.X);
        Assert.Equal(label.DrawSize, parent.DrawSize);

        // Partial explicit width keeps auto-sized height.
        label.Width = 300f;
        Assert.Equal(300f, label.DrawSize.X);
        Assert.Equal(label.TextBounds.Y, label.DrawSize.Y);

        // RelativeSizeAxes overrides auto-sizing on that axis.
        var fixedParent = new Container { Size = new Vector2(400f, 200f) };
        var relativeLabel = new SpriteText
        {
            FontStore = fontCache,
            Text = "Hello",
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(0.5f, 0f),
        };
        fixedParent.Add(relativeLabel);

        Assert.Equal(200f, relativeLabel.DrawSize.X);
        Assert.Equal(relativeLabel.TextBounds.Y, relativeLabel.DrawSize.Y);
    }

    [Fact]
    public void ExplicitWidthHonorsTextAlignmentInDrawNode()
    {
        using var nullRenderer = new NullRenderer(800, 600);
        using var fontCache = createFontCacheWithBuiltInInter(nullRenderer);

        var label = new SpriteText
        {
            FontStore = fontCache,
            Text = "Hi",
            Font = FontUsage.DEFAULT.With(size: 20f),
            Width = 200f,
            TextAlignment = TextAlignment.Left,
        };

        using var recorder = new RecordingRenderer();
        var node = Assert.IsType<SpriteTextDrawNode>(label.GenerateDrawNodeSubtree(0));
        node.Draw(recorder);
        var leftFirstX = recorder.DrawCalls[0].Destination.TopLeft.X;

        var slack = 200f - label.TextBounds.X;
        Assert.True(slack > 0f);

        recorder.DrawCalls.Clear();
        label.TextAlignment = TextAlignment.Centre;
        _ = label.GenerateDrawNodeSubtree(0);
        node.Draw(recorder);
        var centreFirstX = recorder.DrawCalls[0].Destination.TopLeft.X;

        recorder.DrawCalls.Clear();
        label.TextAlignment = TextAlignment.Right;
        _ = label.GenerateDrawNodeSubtree(0);
        node.Draw(recorder);
        var rightFirstX = recorder.DrawCalls[0].Destination.TopLeft.X;

        Assert.Equal(leftFirstX + (slack * 0.5f), centreFirstX, precision: 2);
        Assert.Equal(leftFirstX + slack, rightFirstX, precision: 2);
    }

    [Fact]
    public void SpriteTextHonorsRotationScaleShearColorAlphaAndMasking()
    {
        using var host = new HeadlessGameHost();
        using var game = new TransformedMaskedSpriteTextGame();

        host.RunFrames(game, 5);

        Assert.True(game.Label.Position.X > 10f);
        Assert.Equal(0.6f, game.Label.Alpha, precision: 3);

        using var recorder = new RecordingRenderer();
        var rootNode = Assert.IsType<CompositeDrawNode>(game.MaskedContainer.GenerateDrawNodeSubtree(0));
        rootNode.Draw(recorder);

        Assert.NotEmpty(recorder.ScissorHistory);
        Assert.Contains(recorder.ScissorHistory, s => s.HasValue);
        Assert.NotEmpty(recorder.DrawCalls);
        Assert.All(recorder.DrawCalls, call =>
        {
            Assert.True(call.IsMsdf);
            Assert.Equal(game.Label.DrawColorInfo.Color, call.Color);
        });
    }

    [Fact]
    public void ShadowPassEmitsShadowQuadsBeforeForegroundWithInheritedAlphaInSingleDrawCall()
    {
        using var host = new HeadlessGameHost();
        using var game = new ShadowSpriteTextGame();

        host.RunFrames(game, 4);

        // "Shadow" = 6 visual glyphs => 6 shadow quads + 6 foreground quads = 12 quads, still 1 MSDF draw call.
        Assert.Equal(1, host.Renderer.LastFrameDrawCallCount);
        Assert.Equal(12, host.Renderer.LastFrameQuadCount);

        using var recorder = new RecordingRenderer();
        var node = Assert.IsType<SpriteTextDrawNode>(game.Label.GenerateDrawNodeSubtree(0));
        node.Draw(recorder);

        Assert.Equal(12, recorder.DrawCalls.Count);

        var expectedShadowColor = new Color4(0f, 0f, 0f, 0.25f); // ShadowColor.A (0.5) * Alpha (0.5).
        var expectedForegroundColor = Color4.WHITE.WithAlpha(0.5f);

        for (var i = 0; i < 6; i++)
        {
            var shadowCall = recorder.DrawCalls[i];
            var fgCall = recorder.DrawCalls[i + 6];

            Assert.Equal(expectedShadowColor, shadowCall.Color);
            Assert.Equal(expectedForegroundColor, fgCall.Color);
            Assert.Equal(fgCall.Destination.TopLeft + new Vector2(2f, 3f), shadowCall.Destination.TopLeft);
        }
    }

    [Fact]
    public void InvalidationDisciplineAvoidsRelayoutAndGlyphCopiesOnTransformOrColorChanges()
    {
        using var nullRenderer = new NullRenderer(800, 600);
        using var fontCache = createFontCacheWithBuiltInInter(nullRenderer);

        var label = new SpriteText
        {
            FontStore = fontCache,
            Text = "Steady",
            Font = FontUsage.DEFAULT.With(size: 18f),
        };

        var node = Assert.IsType<SpriteTextDrawNode>(label.GenerateDrawNodeSubtree(0));
        Assert.Equal(1, label.LayoutComputationCount);
        Assert.Equal(1, node.GlyphCopyCount);

        // Animating transform, color, alpha, and shadow properties must NOT recompute layout or copy glyphs.
        label.Position = new Vector2(40f, 25f);
        label.Rotation = 30f;
        label.Scale = new Vector2(1.5f, 1.5f);
        label.Shear = new Vector2(0.1f, 0f);
        label.Color = Color4.CYAN;
        label.Alpha = 0.75f;
        label.Shadow = true;
        label.ShadowColor = Color4.RED;
        label.ShadowOffset = new Vector2(2f, 2f);

        _ = label.GenerateDrawNodeSubtree(0);

        Assert.Equal(1, label.LayoutComputationCount);
        Assert.Equal(1, node.GlyphCopyCount);

        // Changing text triggers exactly one new layout and one glyph copy.
        label.Text = "Updated";
        _ = label.GenerateDrawNodeSubtree(0);

        Assert.Equal(2, label.LayoutComputationCount);
        Assert.Equal(2, node.GlyphCopyCount);
    }

    [Fact]
    public void BatchesAllGlyphsPerAtlasInSingleDrawCallForRasterizedTrueTypeAtlas()
    {
        using var host = new HeadlessGameHost();
        using var game = new RasterizedBatchSpriteTextGame();

        host.RunFrames(game, 4);

        // "AAVVggAV" = 8 visual glyphs from a single RasterizedFontAtlas page => 1 batched draw call.
        Assert.Equal(1, host.Renderer.LastFrameDrawCallCount);
        Assert.Equal(8, host.Renderer.LastFrameQuadCount);
    }

    [Fact]
    public void SteadyStateUpdateDrawNodeSyncAndDrawAllocateZeroBytes()
    {
        using var nullRenderer = new NullRenderer(800, 600);
        using var fontCache = createFontCacheWithBuiltInInter(nullRenderer);

        var root = new Container { Size = new Vector2(800f, 600f) };
        var label = new SpriteText
        {
            FontStore = fontCache,
            Text = "Zero Allocation Text",
            Font = FontUsage.DEFAULT.With(size: 20f),
            Shadow = true,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };
        root.Add(label);

        // Warm up all 3 triple-buffered draw-node slots and renderer batch buffers.
        for (var slot = 0; slot < 3; slot++)
        {
            root.UpdateSubTree();
            var warmNode = root.GenerateDrawNodeSubtree(slot);
            Assert.NotNull(warmNode);
            nullRenderer.BeginFrame();
            warmNode.Draw(nullRenderer);
            nullRenderer.EndFrame();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var frame = 0; frame < 90; frame++)
        {
            label.Position = new Vector2(frame * 0.5f, frame * 0.25f);
            label.Rotation = frame;
            label.Alpha = 0.5f + ((frame % 50) * 0.01f);

            root.UpdateSubTree();
            var node = root.GenerateDrawNodeSubtree(frame % 3);
            nullRenderer.BeginFrame();
            node!.Draw(nullRenderer);
            nullRenderer.EndFrame();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void InvalidSpriteTextPropertiesThrowArgumentOutOfRangeException()
    {
        using var label = new SpriteText();

        Assert.Throws<ArgumentOutOfRangeException>(() => label.MaxWidth = -5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => label.MaxWidth = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => label.TextAlignment = (TextAlignment)42);
        Assert.Throws<ArgumentOutOfRangeException>(() => label.Spacing = new Vector2(float.PositiveInfinity, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => label.ShadowOffset = new Vector2(0f, float.NaN));
    }

    private static FontCache createFontCacheWithBuiltInInter(IRenderer renderer)
        => new(renderer, new MemoryResourceProvider());

    private sealed class BuiltInInterSpriteTextGame : Game
    {
        private int updates;

        public Container Wrapper { get; private set; } = null!;

        public SpriteText Label { get; private set; } = null!;

        protected override void Load()
        {
            Label = new SpriteText
            {
                Text = "Hello World",
                Font = FontUsage.DEFAULT.With(size: 24f),
            };

            Wrapper = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Padding = MarginPadding.All(10f),
            };
            Wrapper.Add(Label);
            Root.Add(Wrapper);
        }

        protected override void Update()
        {
            base.Update();

            if (++updates >= 2)
                Assert.True(SpinWait.SpinUntil(() => Renderer.LastFrameQuadCount > 0, TimeSpan.FromSeconds(5)));
        }
    }

    private sealed class TransformedMaskedSpriteTextGame : Game
    {
        public Container MaskedContainer { get; private set; } = null!;

        public SpriteText Label { get; private set; } = null!;

        protected override void Load()
        {
            Label = new SpriteText
            {
                Text = "Masked & Animated",
                Font = FontUsage.DEFAULT.With(size: 20f),
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Position = new Vector2(10f, 0f),
                Rotation = 15f,
                Scale = new Vector2(1.25f, 1.25f),
                Shear = new Vector2(0.1f, 0f),
                Color = Color4.YELLOW,
                Alpha = 0.6f,
            };

            MaskedContainer = new Container
            {
                Position = new Vector2(50f, 50f),
                Size = new Vector2(120f, 60f),
                Masking = true,
            };
            MaskedContainer.Add(Label);
            Root.Add(MaskedContainer);
        }

        protected override void Update()
        {
            base.Update();
            Label.Position = new Vector2(Label.Position.X + 2f, Label.Position.Y);
        }
    }

    private sealed class ShadowSpriteTextGame : Game
    {
        private int updates;

        public SpriteText Label { get; private set; } = null!;

        protected override void Load()
        {
            Label = new SpriteText
            {
                Text = "Shadow",
                Font = FontUsage.DEFAULT.With(size: 22f),
                Alpha = 0.5f,
                Shadow = true,
                ShadowColor = new Color4(0f, 0f, 0f, 0.5f),
                ShadowOffset = new Vector2(2f, 3f),
            };
            Root.Add(Label);
        }

        protected override void Update()
        {
            base.Update();

            if (++updates >= 2)
                Assert.True(SpinWait.SpinUntil(() => Renderer.LastFrameQuadCount > 0, TimeSpan.FromSeconds(5)));
        }
    }

    private sealed class RasterizedBatchSpriteTextGame : Game
    {
        private int updates;

        protected override void Load()
        {
            var embedded = new AssemblyResourceProvider(typeof(SpriteTextTests).Assembly, text_fixtures_prefix);
            Resources.AddProvider(embedded, leaveOpen: false);
            _ = Fonts.LoadTrueType("CompactTtf", "compact-test.ttf")
                ?? throw new InvalidOperationException("Failed to load compact-test.ttf fixture.");

            Root.Add(new SpriteText
            {
                Text = "AAVVggAV",
                Font = new FontUsage("CompactTtf", 20f),
            });
        }

        protected override void Update()
        {
            base.Update();

            if (++updates >= 2)
                Assert.True(SpinWait.SpinUntil(() => Renderer.LastFrameQuadCount > 0, TimeSpan.FromSeconds(5)));
        }
    }

    private sealed class RecordingRenderer : IRenderer, IDisposable
    {
        private readonly DummyTexture whitePixel = new(1, 1);

        public Viewport Viewport { get; } = new(new RectangleI(0, 0, 800, 600));

        public ITexture WhitePixel => whitePixel;

        public int LastFrameDrawCallCount => DrawCalls.Count;

        public int LastFrameQuadCount => DrawCalls.Count;

        public List<RecordedDrawCall> DrawCalls { get; } = [];

        public List<RectangleI?> ScissorHistory { get; } = [];

        public ITexture CreateTexture(int width, int height) => new DummyTexture(width, height);

        public void Clear(Color4 color)
        {
        }

        public void SetBlending(BlendingParameters blending)
        {
        }

        public void SetSampler(TextureSamplerParameters sampler)
        {
        }

        public void SetScissor(RectangleI? scissor) => ScissorHistory.Add(scissor);

        public void PushMasking(in MaskingParameters masking)
        {
        }

        public void PopMasking()
        {
        }

        public void SetProjection(Matrix4x4? projection)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, Color4 color)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), new RectangleF(0f, 0f, 1f, 1f), color, IsMsdf: false));

        public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), new RectangleF(0f, 0f, 1f, 1f), color, IsMsdf: false));

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), textureCoords, color, IsMsdf: false));

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), textureCoords, color, IsMsdf: false));

        public void DrawQuad(ITexture texture, Quad destination, Color4 color)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, new RectangleF(0f, 0f, 1f, 1f), color, IsMsdf: false));

        public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, new RectangleF(0f, 0f, 1f, 1f), color, IsMsdf: false));

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, textureCoords, color, IsMsdf: false));

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, textureCoords, color, IsMsdf: false));

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), textureCoords, color, IsMsdf: true));

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(new RecordedDrawCall(texture, new Quad(destination), textureCoords, color, IsMsdf: true));

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, textureCoords, color, IsMsdf: true));

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(new RecordedDrawCall(texture, destination, textureCoords, color, IsMsdf: true));

        public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
        {
        }

        public void DrawEdgeEffect(
            RectangleF destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
        {
        }

        public void DrawEdgeEffect(
            Quad destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
        {
        }

        public void Dispose() => whitePixel.Dispose();

        private sealed class DummyTexture : ITexture
        {
            public DummyTexture(int width, int height)
            {
                Width = width;
                Height = height;
            }

            public int Width { get; }

            public int Height { get; }

            public void SetData(ReadOnlySpan<byte> rgbaPixels)
            {
            }

            public void SetData(RectangleI destination, ReadOnlySpan<byte> rgbaPixels)
            {
            }

            public void Dispose()
            {
            }
        }
    }

    private readonly record struct RecordedDrawCall(
        ITexture Texture,
        Quad Destination,
        RectangleF TextureCoords,
        ColorInfo Color,
        bool IsMsdf);
}
