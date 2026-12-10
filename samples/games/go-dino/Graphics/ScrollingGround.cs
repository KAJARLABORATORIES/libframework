using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Seamless horizontally scrolling desert ground strip aligned to the playfield horizon.
/// </summary>
internal sealed partial class ScrollingGround : Container
{
    public const float HORIZON_Y = 820f;

    private const float tile_width = 512f;
    private const float tile_height = 128f;
    private const float horizon_offset_in_tile = 16f;
    private const int tile_count = 5;

    private static readonly RectangleF ground_uv = new(0f, 32f / 64f, 1f, 32f / 64f);

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] tiles = new Sprite[tile_count];

    public ScrollingGround()
    {
        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, tile_height);
        Position = new Vector2(0f, HORIZON_Y - horizon_offset_in_tile);
    }

    protected override void Load()
    {
        base.Load();

        var envTexture = textures.Get("environment-sheet");

        for (var i = 0; i < tile_count; i++)
        {
            var tile = new Sprite
            {
                Texture = envTexture,
                TextureCoords = ground_uv,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
                Position = new Vector2(i * tile_width, 0f),
                Size = new Vector2(tile_width, tile_height),
                Color = Color4.FromRgba(0x535863FF),
            };
            tiles[i] = tile;
            Add(tile);
        }
    }

    public void SetNightMode(bool night)
    {
        var tint = night ? Color4.FromRgba(0xC5D0E0FF) : Color4.FromRgba(0x535863FF);
        for (var i = 0; i < tiles.Length; i++)
            tiles[i]?.Color = tint;
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        var delta = worldSpeed * deltaSeconds;
        var span = tile_width * tile_count;

        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            tile.X -= delta;
            if (tile.X <= -tile_width)
                tile.X += span;
        }
    }

    public void Reset()
    {
        for (var i = 0; i < tiles.Length; i++)
            tiles[i]?.X = i * tile_width;
    }
}
