using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Objects;

internal enum CactusVariant
{
    Small = 0,
    Tall = 1,
    Double = 2,
}

/// <summary>
/// Ground cactus obstacle with small, tall, and blooming double-cluster 16-bit variants.
/// </summary>
internal sealed partial class CactusObstacle : Obstacle
{
    private static readonly RectangleF[] variant_uvs =
    [
        new(0f / 5f, 0f, 1f / 5f, 1f),
        new(1f / 5f, 0f, 1f / 5f, 1f),
        new(2f / 5f, 0f, 1f / 5f, 1f),
    ];

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly CactusVariant variant;
    private Sprite sprite = null!;
    private bool nightMode;

    public CactusObstacle(CactusVariant variant, float spawnX, bool nightMode)
    {
        this.variant = variant;
        this.nightMode = nightMode;

        var size = variant == CactusVariant.Small ? 140f : 160f;
        var bottomOffset = variant == CactusVariant.Small ? 126f : 144f;

        Size = new Vector2(size);
        Position = new Vector2(spawnX, ScrollingGround.HORIZON_Y - bottomOffset);
    }

    public override RectangleF Hitbox => variant switch
    {
        CactusVariant.Small => new RectangleF(X + 44f, Y + 40f, 52f, 84f),
        CactusVariant.Tall => new RectangleF(X + 42f, Y + 18f, 68f, 122f),
        CactusVariant.Double => new RectangleF(X + 20f, Y + 28f, 114f, 112f),
        _ => new RectangleF(X + 40f, Y + 32f, 60f, 92f),
    };

    protected override void Load()
    {
        base.Load();

        sprite = new Sprite
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Texture = textures.Get("obstacles-sheet"),
            TextureCoords = variant_uvs[(int)variant],
            Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            Color = getTint(nightMode),
        };

        Add(sprite);
    }

    public override void SetNightMode(bool night)
    {
        nightMode = night;
        sprite?.Color = getTint(night);
    }

    private static Color4 getTint(bool night)
        => night ? Color4.FromRgba(0xB8CBE6FF) : Color4.WHITE;
}
