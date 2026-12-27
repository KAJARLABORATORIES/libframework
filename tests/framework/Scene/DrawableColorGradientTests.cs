using System.Numerics;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Tests.Scene;

public sealed class DrawableColorGradientTests
{
    [Fact]
    public void ChildInsideGradientParentSamplesSubQuadAndUpdatesWhenMovedOrResized()
    {
        using var parent = new Container
        {
            Size = new Vector2(200f, 100f),
            Color = ColorInfo.HorizontalGradient(new Color4(1f, 0f, 0f, 1f), new Color4(0f, 0f, 1f, 1f)),
        };

        var child = new Box
        {
            Position = new Vector2(50f, 0f),
            Size = new Vector2(100f, 100f),
            Color = Color4.WHITE,
        };

        parent.Add(child);

        var colorAtMiddle = child.DrawColorInfo.Color;
        Assert.False(colorAtMiddle.HasSingleColor);
        assertColorClose(new Color4(0.75f, 0f, 0.25f, 1f), colorAtMiddle.TopLeft);
        assertColorClose(new Color4(0.25f, 0f, 0.75f, 1f), colorAtMiddle.TopRight);
        assertColorClose(new Color4(0.25f, 0f, 0.75f, 1f), colorAtMiddle.BottomRight);
        assertColorClose(new Color4(0.75f, 0f, 0.25f, 1f), colorAtMiddle.BottomLeft);

        // Moving child inside gradient parent must invalidate and re-sample DrawColorInfo.
        child.Position = new Vector2(100f, 0f);
        var colorAtRightHalf = child.DrawColorInfo.Color;
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 1f), colorAtRightHalf.TopLeft);
        assertColorClose(new Color4(0f, 0f, 1f, 1f), colorAtRightHalf.TopRight);

        // Resizing child must also re-sample DrawColorInfo.
        child.Size = new Vector2(50f, 100f);
        var colorAfterResize = child.DrawColorInfo.Color;
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 1f), colorAfterResize.TopLeft);
        assertColorClose(new Color4(0.25f, 0f, 0.75f, 1f), colorAfterResize.TopRight);
    }

    [Fact]
    public void GrandchildInheritsMultiLevelGradientAndUpdatesWhenIntermediateParentMoves()
    {
        using var grandparent = new Container
        {
            Size = new Vector2(200f, 100f),
            Color = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE),
        };

        var parent = new Container
        {
            Position = new Vector2(0f, 0f),
            Size = new Vector2(100f, 100f),
        };

        var child = new Box
        {
            Position = new Vector2(0f, 0f),
            Size = new Vector2(50f, 100f),
            Color = ColorInfo.VerticalGradient(Color4.WHITE, new Color4(1f, 1f, 1f, 0.5f)),
            Alpha = 0.5f,
        };

        parent.Add(child);
        grandparent.Add(parent);

        var initial = child.DrawColorInfo.Color;
        assertColorClose(new Color4(1f, 0f, 0f, 0.5f), initial.TopLeft);
        assertColorClose(new Color4(0.75f, 0f, 0.25f, 0.5f), initial.TopRight);
        assertColorClose(new Color4(0.75f, 0f, 0.25f, 0.25f), initial.BottomRight);
        assertColorClose(new Color4(1f, 0f, 0f, 0.25f), initial.BottomLeft);

        // Shifting intermediate parent to [100..200] moves child to [100..150] in grandparent space.
        parent.X = 100f;
        var shifted = child.DrawColorInfo.Color;
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 0.5f), shifted.TopLeft);
        assertColorClose(new Color4(0.25f, 0f, 0.75f, 0.5f), shifted.TopRight);
        assertColorClose(new Color4(0.25f, 0f, 0.75f, 0.25f), shifted.BottomRight);
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 0.25f), shifted.BottomLeft);
    }

    [Fact]
    public void RotatedChildInsideGradientParentSamplesTransformedCornerPositions()
    {
        using var parent = new Container
        {
            Size = new Vector2(100f, 100f),
            Color = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE),
        };

        var child = new Box
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(100f, 100f),
            Rotation = 180f,
        };

        parent.Add(child);

        // 180° rotation swaps left/right corners relative to parent space.
        var sampled = child.DrawColorInfo.Color;
        assertColorClose(Color4.BLUE, sampled.TopLeft);
        assertColorClose(Color4.RED, sampled.TopRight);
        assertColorClose(Color4.RED, sampled.BottomRight);
        assertColorClose(Color4.BLUE, sampled.BottomLeft);
    }

    [Fact]
    public void BoxAndSpriteDrawNodesForwardPerCornerColorInfoToRenderer()
    {
        var renderer = new RecordingColorRenderer();
        var gradient = new ColorInfo(Color4.RED, Color4.GREEN, Color4.BLUE, Color4.YELLOW);

        using var box = new Box
        {
            Size = new Vector2(40f, 20f),
            Color = gradient,
            Alpha = 0.5f,
        };

        var boxNode = box.GenerateDrawNodeSubtree(0);
        Assert.NotNull(boxNode);
        boxNode.Draw(renderer);

        Assert.Single(renderer.DrawCalls);
        Assert.Equal(gradient.MultiplyAlpha(0.5f), renderer.DrawCalls[0]);

        using var texture = renderer.CreateTexture(8, 8);
        using var sprite = new Sprite
        {
            Texture = texture,
            Size = new Vector2(32f, 16f),
            Color = gradient,
        };

        renderer.DrawCalls.Clear();
        var spriteNode = sprite.GenerateDrawNodeSubtree(0);
        Assert.NotNull(spriteNode);
        spriteNode.Draw(renderer);

        Assert.Single(renderer.DrawCalls);
        Assert.Equal(gradient, renderer.DrawCalls[0]);
    }

    [Fact]
    public void SpriteTextDrawNodeInterpolatesGradientContinuouslyAcrossGlyphsAndShadow()
    {
        using var renderer = new RecordingColorRenderer();
        using var fontStore = new StubFontStore(renderer.CreateTexture(32, 32));

        using var label = new SpriteText
        {
            FontStore = fontStore,
            Text = "AB",
            Font = new FontUsage(family: "Stub", size: 20f),
            Color = ColorInfo.HorizontalGradient(new Color4(1f, 0f, 0f, 1f), new Color4(0f, 0f, 1f, 0.2f)),
            Shadow = true,
            ShadowColor = new Color4(0f, 0f, 0f, 0.5f),
            ShadowOffset = new Vector2(1f, 1f),
        };

        var node = label.GenerateDrawNodeSubtree(0);
        Assert.NotNull(node);
        node.Draw(renderer);

        // 2 shadow glyphs + 2 foreground glyphs = 4 draws.
        Assert.Equal(4, renderer.DrawCalls.Count);

        var shadowA = renderer.DrawCalls[0];
        var shadowB = renderer.DrawCalls[1];
        var fgA = renderer.DrawCalls[2];
        var fgB = renderer.DrawCalls[3];

        // Glyph A covers left half [0..0.5], glyph B covers right half [0.5..1.0].
        assertColorClose(new Color4(1f, 0f, 0f, 1f), fgA.TopLeft);
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 0.6f), fgA.TopRight);
        assertColorClose(new Color4(0.5f, 0f, 0.5f, 0.6f), fgB.TopLeft);
        assertColorClose(new Color4(0f, 0f, 1f, 0.2f), fgB.TopRight);

        // Shadow alpha modulates per-corner by foreground alpha.
        Assert.Equal(0.5f, shadowA.TopLeft.A, precision: 4);
        Assert.Equal(0.3f, shadowA.TopRight.A, precision: 4);
        Assert.Equal(0.3f, shadowB.TopLeft.A, precision: 4);
        Assert.Equal(0.1f, shadowB.TopRight.A, precision: 4);
    }

    private static void assertColorClose(Color4 expected, Color4 actual)
    {
        Assert.Equal(expected.R, actual.R, precision: 4);
        Assert.Equal(expected.G, actual.G, precision: 4);
        Assert.Equal(expected.B, actual.B, precision: 4);
        Assert.Equal(expected.A, actual.A, precision: 4);
    }

    private sealed class RecordingColorRenderer : IRenderer, IDisposable
    {
        private readonly DummyTexture whitePixel = new(1, 1);

        public List<ColorInfo> DrawCalls { get; } = [];

        public Viewport Viewport => new(800, 600);

        public ITexture WhitePixel => whitePixel;

        public int LastFrameDrawCallCount => DrawCalls.Count;

        public int LastFrameQuadCount => DrawCalls.Count;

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

        public void SetScissor(RectangleI? scissor)
        {
        }

        public void PushMasking(in MaskingParameters masking)
        {
        }

        public void PopMasking()
        {
        }

        public void SetProjection(Matrix4x4? projection)
        {
        }

        public void DrawQuad(ITexture texture, RectangleF destination, Color4 color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, RectangleF destination, in ColorInfo color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, Quad destination, Color4 color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, Quad destination, in ColorInfo color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color) => DrawCalls.Add(color);

        public void DrawQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color) => DrawCalls.Add(color);

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(color);

        public void DrawMsdfQuad(ITexture texture, RectangleF destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(color);

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, Color4 color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(color);

        public void DrawMsdfQuad(ITexture texture, Quad destination, RectangleF textureCoords, in ColorInfo color, in MsdfRenderParameters parameters)
            => DrawCalls.Add(color);

        public void DrawRoundedRect(RectangleF destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
            => DrawCalls.Add(fillColor);

        public void DrawRoundedRect(Quad destination, in ColorInfo fillColor, in RoundedRectParameters parameters)
            => DrawCalls.Add(fillColor);

        public void DrawRoundedBorder(RectangleF destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
            => DrawCalls.Add(borderColor);

        public void DrawRoundedBorder(Quad destination, in ColorInfo borderColor, in RoundedRectParameters parameters)
            => DrawCalls.Add(borderColor);

        public void DrawEdgeEffect(
            RectangleF destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
            => DrawCalls.Add(parameters.Color);

        public void DrawEdgeEffect(
            Quad destination,
            Matrix3x2 matrixInverse,
            Vector2 size,
            CornerRadius cornerRadius,
            in EdgeEffectParameters parameters,
            float smoothness = 1f)
            => DrawCalls.Add(parameters.Color);

        public void Dispose() => whitePixel.Dispose();

        private sealed class DummyTexture(int width, int height) : ITexture
        {
            public int Width { get; } = width;

            public int Height { get; } = height;

            public void SetData(ReadOnlySpan<byte> rgba8Pixels)
            {
            }

            public void SetData(RectangleI region, ReadOnlySpan<byte> rgba8Pixels)
            {
            }

            public void Dispose()
            {
            }
        }
    }

    private sealed class StubFontStore(ITexture texture) : IFontStore, IDisposable
    {
        private readonly StubAtlas atlas = new(texture);

        public IFontAtlas? GetAtlas(FontUsage font) => atlas;

        public bool TryGetGlyph(FontUsage font, System.Text.Rune codepoint, out ResolvedGlyph glyph)
            => atlas.TryGetGlyph(codepoint, font.Size, out glyph);

        public float GetKerning(FontUsage font, System.Text.Rune left, System.Text.Rune right) => 0f;

        public void Dispose() => texture.Dispose();

        private sealed class StubAtlas(ITexture texture) : IFontAtlas
        {
            public GlyphAtlasKind Kind => GlyphAtlasKind.Msdf;

            public FontMetrics Metrics { get; } = new(ascender: 0.8f, descender: -0.2f, lineHeight: 1f, underlinePosition: -0.1f, underlineThickness: 0.05f);

            public bool TryGetGlyph(System.Text.Rune codepoint, float fontSize, out ResolvedGlyph glyph)
            {
                var metrics = new GlyphMetrics(
                    new RectangleF(0f, 0f, 0.5f, 0.5f),
                    new Vector2(0f, -0.8f),
                    new Vector2(0.5f, 1f),
                    xAdvance: 0.5f,
                    pageIndex: 0);

                glyph = new ResolvedGlyph(metrics, texture, GlyphAtlasKind.Msdf, new MsdfRenderParameters(4f, 32, 32));
                return true;
            }

            public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
                => TryGetGlyph(new System.Text.Rune('?'), fontSize, out glyph);

            public float GetKerning(System.Text.Rune left, System.Text.Rune right) => 0f;

            public void Dispose()
            {
            }
        }
    }
}
