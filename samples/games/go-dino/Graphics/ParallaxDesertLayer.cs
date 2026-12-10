using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Renders two seamless multi-speed parallax horizon layers (far canyon mesas and mid rolling sand dunes).
/// </summary>
internal sealed partial class ParallaxDesertLayer : Container
{
    private const float tile_width = 1024f;
    private const float mesa_height = 200f;
    private const float dune_height = 144f;
    private const int tile_count = 3;

    private static readonly RectangleF mesa_uv = new(0f, 0.5f, 1f, 0.25f);
    private static readonly RectangleF dune_uv = new(0f, 0.75f, 1f, 0.25f);

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] mesaTiles = new Sprite[tile_count];
    private readonly Sprite[] duneTiles = new Sprite[tile_count];

    public ParallaxDesertLayer()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    protected override void Load()
    {
        base.Load();

        var desertTexture = textures.Get("parallax-desert");

        for (var i = 0; i < tile_count; i++)
        {
            var mesa = new Sprite
            {
                Texture = desertTexture,
                TextureCoords = mesa_uv,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
                Position = new Vector2(i * tile_width, ScrollingGround.HORIZON_Y - mesa_height),
                Size = new Vector2(tile_width, mesa_height),
                Color = Color4.WHITE,
                Depth = 5f,
            };
            mesaTiles[i] = mesa;
            Add(mesa);

            var dune = new Sprite
            {
                Texture = desertTexture,
                TextureCoords = dune_uv,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
                Position = new Vector2(i * tile_width, ScrollingGround.HORIZON_Y - dune_height + 24f),
                Size = new Vector2(tile_width, dune_height),
                Color = Color4.WHITE,
                Depth = 1f,
            };
            duneTiles[i] = dune;
            Add(dune);
        }
    }

    public void SetNightMode(bool night)
    {
        var mesaTint = night ? Color4.FromRgba(0x4C5880FF) : Color4.WHITE;
        var duneTint = night ? Color4.FromRgba(0x424E6EFF) : Color4.WHITE;

        for (var i = 0; i < tile_count; i++)
        {
            mesaTiles[i]?.Color = mesaTint;
            duneTiles[i]?.Color = duneTint;
        }
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        advanceLayer(mesaTiles, worldSpeed * 0.06f * deltaSeconds);
        advanceLayer(duneTiles, worldSpeed * 0.14f * deltaSeconds);
    }

    public void Reset()
    {
        for (var i = 0; i < tile_count; i++)
        {
            mesaTiles[i]?.X = i * tile_width;
            duneTiles[i]?.X = i * tile_width;
        }
    }

    private static void advanceLayer(Sprite[] tiles, float delta)
    {
        var span = tile_width * tile_count;

        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            if (tile is null)
                continue;

            tile.X -= delta;
            if (tile.X <= -tile_width)
                tile.X += span;
        }
    }
}
