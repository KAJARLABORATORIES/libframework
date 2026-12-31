using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.VisualTests.Scenes.Graphics;

/// <summary>
/// Visual test verifying <see cref="Sprite"/> procedural textures (<see cref="IRenderer.CreateTexture"/> and sub-region
/// <see cref="ITexture.SetData(RectangleI, ReadOnlySpan{byte})"/>), <see cref="TextureCache"/> PNG decoding via
/// <see cref="MemoryResourceProvider"/>, <see cref="TextureSamplerParameters"/>, UV <see cref="Sprite.TextureCoords"/>,
/// <see cref="BlendingParameters"/>, auto-sizing, and <see langword="null"/> texture safety.
/// </summary>
[TestScene(Name = "Sprite & Textures", Group = "Graphics")]
public sealed partial class SpriteTestScene : TestScene
{
    [Resolved]
    private IRenderer renderer = null!;

    [Resolved(CanBeNull = true)]
    private GameHost? host;

    private ITexture? checkerboardTexture;
    private ITexture? subRegionTexture;
    private ITexture? cachedTexture;
    private MemoryResourceProvider? memoryResources;
    private TextureCache? localTextureCache;

    private Sprite? nearestSprite;
    private Sprite? linearSprite;
    private Sprite? tiledSprite;
    private Sprite? subUvSprite;
    private Sprite? cachedPngAutoSizeSprite;
    private Sprite? nullTextureSprite;
    private Sprite? additiveSprite;
    private Sprite? noneBlendSprite;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteTestScene"/> class.
    /// </summary>
    public SpriteTestScene()
    {
        AddStep("Create procedural textures, TextureCache PNG, and Sprite showcase", () =>
        {
            Clear();
            ensureTexturesCreated();
            TestAssert.NotNull(checkerboardTexture);
            TestAssert.NotNull(subRegionTexture);
            TestAssert.NotNull(cachedTexture);

            nearestSprite = new Sprite
            {
                Position = new Vector2(24f, 44f),
                Size = new Vector2(96f, 96f),
                Texture = checkerboardTexture,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            };

            linearSprite = new Sprite
            {
                Position = new Vector2(140f, 44f),
                Size = new Vector2(96f, 96f),
                Texture = checkerboardTexture,
                Sampler = TextureSamplerParameters.LINEAR_CLAMP,
            };

            tiledSprite = new Sprite
            {
                Position = new Vector2(256f, 44f),
                Size = new Vector2(96f, 96f),
                Texture = checkerboardTexture,
                TextureCoords = new RectangleF(0f, 0f, 3f, 3f),
                Sampler = TextureSamplerParameters.NEAREST_REPEAT,
            };

            subUvSprite = new Sprite
            {
                Position = new Vector2(372f, 44f),
                Size = new Vector2(96f, 96f),
                Texture = subRegionTexture,
                TextureCoords = new RectangleF(0.25f, 0.25f, 0.5f, 0.5f),
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            };

            // Auto-sized from cached PNG dimensions (48x32) when Size is left at Vector2.Zero.
            cachedPngAutoSizeSprite = new Sprite
            {
                Position = new Vector2(492f, 68f),
                Texture = cachedTexture,
                Sampler = TextureSamplerParameters.LINEAR_CLAMP,
            };

            // Edge case: null Texture should safely skip drawing without throwing.
            nullTextureSprite = new Sprite
            {
                Position = new Vector2(560f, 68f),
                Size = new Vector2(48f, 48f),
                Texture = null,
            };

            // Blending modes comparison over a dark card.
            var blendBackdrop = new RoundedBox
            {
                Position = new Vector2(24f, 176f),
                Size = new Vector2(540f, 132f),
                CornerRadius = 12f,
                Color = Color4.FromRgba(0x161B22FF),
                BorderThickness = 1f,
                BorderColor = Color4.FromRgba(0x30363DFF),
            };

            var alphaBase = new Sprite
            {
                Position = new Vector2(48f, 200f),
                Size = new Vector2(72f, 72f),
                Texture = subRegionTexture,
                Color = Color4.FromRgba(0x38BDF8CC),
                Blending = BlendingParameters.ALPHA,
            };

            var additiveUnderlay = new Box
            {
                Position = new Vector2(180f, 200f),
                Size = new Vector2(72f, 72f),
                Color = Color4.FromRgba(0x1F6FEBFF),
            };

            additiveSprite = new Sprite
            {
                Position = new Vector2(210f, 214f),
                Size = new Vector2(72f, 72f),
                Texture = subRegionTexture,
                Color = Color4.FromRgba(0xF778BACC),
                Blending = BlendingParameters.ADDITIVE,
            };

            var premulSprite = new Sprite
            {
                Position = new Vector2(332f, 200f),
                Size = new Vector2(72f, 72f),
                Texture = cachedTexture,
                Color = Color4.WHITE.WithAlpha(0.75f),
                Blending = BlendingParameters.PREMULTIPLIED_ALPHA,
            };

            noneBlendSprite = new Sprite
            {
                Position = new Vector2(452f, 200f),
                Size = new Vector2(72f, 72f),
                Texture = cachedTexture,
                Color = Color4.WHITE.WithAlpha(0.5f),
                Blending = BlendingParameters.NONE,
            };

            AddRange([
                createCaption("Nearest", 24f, 20f),
                createCaption("Linear", 140f, 20f),
                createCaption("Tiled 3x", 256f, 20f),
                createCaption("UV Sub-Rect", 372f, 20f),
                createCaption("PNG AutoSize", 492f, 20f),
                nearestSprite,
                linearSprite,
                tiledSprite,
                subUvSprite,
                cachedPngAutoSizeSprite,
                nullTextureSprite,
                blendBackdrop,
                createCaption("Alpha", 48f, 280f),
                createCaption("Additive", 190f, 280f),
                createCaption("Premultiplied", 324f, 280f),
                createCaption("None", 464f, 280f),
                alphaBase,
                additiveUnderlay,
                additiveSprite,
                premulSprite,
                noneBlendSprite,
            ]);
        });

        AddToggleStep("Use Linear Repeat on tiled sprite", useLinear =>
        {
            tiledSprite?.Sampler = useLinear
                ? TextureSamplerParameters.LINEAR_REPEAT
                : TextureSamplerParameters.NEAREST_REPEAT;
        });

        AddSliderStep("UV tile repeat", 1f, 6f, 3f, repeat =>
        {
            tiledSprite?.TextureCoords = new RectangleF(0f, 0f, repeat, repeat);
        });

        AddAssert("Sprites resolved auto-size, UV coordinates, samplers, and blending parameters", () =>
        {
            TestAssert.NotNull(nearestSprite);
            TestAssert.NotNull(linearSprite);
            TestAssert.NotNull(tiledSprite);
            TestAssert.NotNull(subUvSprite);
            TestAssert.NotNull(cachedPngAutoSizeSprite);
            TestAssert.NotNull(nullTextureSprite);
            TestAssert.NotNull(additiveSprite);
            TestAssert.NotNull(noneBlendSprite);

            TestAssert.Equal(TextureSamplerParameters.NEAREST_CLAMP, nearestSprite.Sampler);
            TestAssert.Equal(TextureSamplerParameters.LINEAR_CLAMP, linearSprite.Sampler);
            TestAssert.Equal(new RectangleF(0.25f, 0.25f, 0.5f, 0.5f), subUvSprite.TextureCoords);
            TestAssert.Equal(new Vector2(48f, 32f), cachedPngAutoSizeSprite.DrawSize);
            TestAssert.Null(nullTextureSprite.Texture);
            TestAssert.Equal(BlendingParameters.ADDITIVE, additiveSprite.Blending);
            TestAssert.Equal(BlendingParameters.NONE, noneBlendSprite.Blending);
            TestAssert.False(noneBlendSprite.Blending.IsEnabled);
        });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            scheduleSafeResourceDisposal();

        base.Dispose(disposing);
    }

    private void ensureTexturesCreated()
    {
        if (checkerboardTexture is not null && subRegionTexture is not null && cachedTexture is not null)
            return;

        // 1. 8x8 high-contrast checkerboard to highlight Nearest vs Linear filtering & Repeat wrapping.
        checkerboardTexture = createCheckerboardTexture(renderer, 8, 8);

        // 2. 16x16 texture exercising full SetData + rectangular sub-region SetData update.
        subRegionTexture = createSubRegionTexture(renderer);

        // 3. In-memory PNG decoded via TextureCache + MemoryResourceProvider (zero external binary files).
        var pngPixels = buildGradientPixels(48, 32);
        var pngBytes = PngEncoder.EncodeRgba8(48, 32, pngPixels);
        memoryResources = new MemoryResourceProvider();
        memoryResources.Add("Textures/procedural-badge.png", pngBytes);
        localTextureCache = new TextureCache(renderer, memoryResources);
        cachedTexture = localTextureCache.Get("Textures/procedural-badge");
    }

    private void scheduleSafeResourceDisposal()
    {
        var cache = localTextureCache;
        var resources = memoryResources;
        var checker = checkerboardTexture;
        var subRegion = subRegionTexture;

        localTextureCache = null;
        memoryResources = null;
        checkerboardTexture = null;
        subRegionTexture = null;
        cachedTexture = null;

        if (cache is null && resources is null && checker is null && subRegion is null)
            return;

        void disposeAll()
        {
            cache?.Dispose();
            resources?.Dispose();
            checker?.Dispose();
            subRegion?.Dispose();
        }

        if (host is { } attachedHost
            && attachedHost.Threads.Draw.State == GameThreadState.Running
            && !attachedHost.IsExitRequested)
        {
            // Defer disposal past the current update frame's triple-buffer publish and one subsequent draw frame
            // so the DrawThread never encounters a disposed GpuTexture while rendering a previous snapshot.
            attachedHost.Threads.Update.Scheduler.Add(() =>
            {
                if (attachedHost.Threads.Draw.State == GameThreadState.Running && !attachedHost.IsExitRequested)
                {
                    attachedHost.Threads.Draw.Scheduler.Add(() =>
                        attachedHost.Threads.Draw.Scheduler.Add(disposeAll));
                }
                else
                {
                    disposeAll();
                }
            });
        }
        else
        {
            disposeAll();
        }
    }

    private static SpriteText createCaption(string text, float x, float y)
        => new()
        {
            Position = new Vector2(x, y),
            Text = text,
            Font = new FontUsage(size: 13f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x8B949EFF),
        };

    private static ITexture createCheckerboardTexture(IRenderer targetRenderer, int width, int height)
    {
        var pixels = new byte[width * height * 4];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = ((y * width) + x) * 4;
                var light = ((x + y) & 1) == 0;
                pixels[offset] = light ? (byte)0xE6 : (byte)0x1F;
                pixels[offset + 1] = light ? (byte)0xED : (byte)0x6F;
                pixels[offset + 2] = light ? (byte)0xF3 : (byte)0xEB;
                pixels[offset + 3] = 0xFF;
            }
        }

        var texture = targetRenderer.CreateTexture(width, height);
        texture.SetData(pixels);
        return texture;
    }

    private static ITexture createSubRegionTexture(IRenderer targetRenderer)
    {
        var basePixels = new byte[16 * 16 * 4];

        for (var i = 0; i < 16 * 16; i++)
        {
            var offset = i * 4;
            basePixels[offset] = 0x21;
            basePixels[offset + 1] = 0x26;
            basePixels[offset + 2] = 0x2D;
            basePixels[offset + 3] = 0xFF;
        }

        var patchPixels = new byte[8 * 8 * 4];

        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                var offset = ((y * 8) + x) * 4;
                patchPixels[offset] = (byte)(80 + (x * 24));
                patchPixels[offset + 1] = (byte)(180 - (y * 12));
                patchPixels[offset + 2] = 0xFF;
                patchPixels[offset + 3] = 0xFF;
            }
        }

        var texture = targetRenderer.CreateTexture(16, 16);
        texture.SetData(basePixels);
        texture.SetData(new RectangleI(4, 4, 8, 8), patchPixels);
        return texture;
    }

    private static byte[] buildGradientPixels(int width, int height)
    {
        var pixels = new byte[width * height * 4];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = ((y * width) + x) * 4;
                pixels[offset] = (byte)((x * 255) / Math.Max(1, width - 1));
                pixels[offset + 1] = (byte)((y * 255) / Math.Max(1, height - 1));
                pixels[offset + 2] = 0xE0;
                pixels[offset + 3] = 0xFF;
            }
        }

        return pixels;
    }
}
