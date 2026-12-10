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
/// Ground cactus obstacle with small, tall, and double-cluster variants.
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

        var size = variant == CactusVariant.Small ? 128f : 136f;
        var bottomOffset = variant == CactusVariant.Small ? 112f : 119f;

        Size = new Vector2(size);
        Position = new Vector2(spawnX, ScrollingGround.HORIZON_Y - bottomOffset);
    }

    public override RectangleF Hitbox => variant switch
    {
        CactusVariant.Small => new RectangleF(X + 38f, Y + 34f, 52f, 76f),
        CactusVariant.Tall => new RectangleF(X + 36f, Y + 16f, 64f, 100f),
        CactusVariant.Double => new RectangleF(X + 20f, Y + 24f, 96f, 92f),
        _ => new RectangleF(X + 36f, Y + 28f, 56f, 80f),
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
        if (sprite is not null)
            sprite.Color = getTint(night);
    }

    private static Color4 getTint(bool night)
        => night ? Color4.FromRgba(0x9FE0A8FF) : Color4.FromRgba(0x2E5E40FF);
}
