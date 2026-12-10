using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Objects;

internal enum PterodactylAltitude
{
    Low = 0,
    Mid = 1,
    High = 2,
}

/// <summary>
/// Animated flying pterodactyl obstacle spawning at jumpable, duckable, or high altitudes.
/// </summary>
internal sealed partial class PterodactylObstacle : Obstacle
{
    private const float sprite_size = 128f;
    private const float flap_interval = 0.16f;

    private static readonly RectangleF flap_up_uv = new(3f / 5f, 0f, 1f / 5f, 1f);
    private static readonly RectangleF flap_down_uv = new(4f / 5f, 0f, 1f / 5f, 1f);

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private Sprite sprite = null!;
    private float flapTimer;
    private bool wingUp;
    private bool nightMode;

    public PterodactylObstacle(PterodactylAltitude altitude, float spawnX, bool nightMode)
    {
        this.nightMode = nightMode;

        var topY = altitude switch
        {
            PterodactylAltitude.Low => ScrollingGround.HORIZON_Y - 114f,
            PterodactylAltitude.Mid => ScrollingGround.HORIZON_Y - 142f,
            PterodactylAltitude.High => ScrollingGround.HORIZON_Y - 235f,
            _ => ScrollingGround.HORIZON_Y - 142f,
        };

        Size = new Vector2(sprite_size);
        Position = new Vector2(spawnX, topY);
    }

    public override RectangleF Hitbox => new(X + 18f, Y + 34f, 84f, 38f);

    protected override void Load()
    {
        base.Load();

        sprite = new Sprite
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Texture = textures.Get("obstacles-sheet"),
            TextureCoords = flap_up_uv,
            Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            Color = getTint(nightMode),
        };

        Add(sprite);
    }

    public override void Step(float deltaSeconds, float worldSpeed)
    {
        base.Step(deltaSeconds, worldSpeed * 1.08f);

        flapTimer += deltaSeconds;
        if (flapTimer >= flap_interval)
        {
            flapTimer -= flap_interval;
            wingUp = !wingUp;
            if (sprite is not null)
                sprite.TextureCoords = wingUp ? flap_up_uv : flap_down_uv;
        }
    }

    public override void SetNightMode(bool night)
    {
        nightMode = night;
        if (sprite is not null)
            sprite.Color = getTint(night);
    }

    private static Color4 getTint(bool night)
        => night ? Color4.FromRgba(0xE8B4B8FF) : Color4.FromRgba(0x5B4B66FF);
}
