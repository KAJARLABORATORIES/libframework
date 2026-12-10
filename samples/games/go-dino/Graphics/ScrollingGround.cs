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

    private const float tile_width = 1024f;
    private const float tile_height = 128f;
    private const float horizon_offset_in_tile = 16f;
    private const int tile_count = 3;

    private static readonly RectangleF ground_uv = new(0f, 32f / 64f, 1f, 32f / 64f);

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] tiles = new Sprite[tile_count];
    private Box subFloorFill = null!;

    public ScrollingGround()
    {
        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, 280f);
        Position = new Vector2(0f, HORIZON_Y - horizon_offset_in_tile);
    }

    protected override void Load()
    {
        base.Load();

        subFloorFill = new Box
        {
            RelativeSizeAxes = Axes.X,
            Position = new Vector2(0f, tile_height - 2f),
            Size = new Vector2(1f, 160f),
            Color = Color4.FromRgba(0xA46634FF),
            Depth = 5f,
        };
        Add(subFloorFill);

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
                Color = Color4.WHITE,
                Depth = 0f,
            };
            tiles[i] = tile;
            Add(tile);
        }
    }

    public void SetNightMode(bool night)
    {
        var tileTint = night ? Color4.FromRgba(0x6E7896FF) : Color4.WHITE;
        for (var i = 0; i < tiles.Length; i++)
            tiles[i]?.Color = tileTint;

        subFloorFill?.Color = night ? Color4.FromRgba(0x404258FF) : Color4.FromRgba(0xA46634FF);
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
