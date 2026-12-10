using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Renders slow-moving parallax pixel-art clouds across the upper sky.
/// </summary>
internal sealed partial class ParallaxCloudLayer : Container
{
    private static readonly RectangleF cloud_uv = new(0f, 0f, 80f / 256f, 32f / 64f);

    private static readonly (float X, float Y, float Scale, float SpeedFactor)[] initial_clouds =
    [
        (240f, 165f, 3.0f, 0.14f),
        (710f, 265f, 2.5f, 0.11f),
        (1170f, 135f, 3.4f, 0.17f),
        (1630f, 235f, 2.75f, 0.13f),
        (2060f, 190f, 3.1f, 0.15f),
    ];

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] clouds = new Sprite[initial_clouds.Length];

    public ParallaxCloudLayer()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    protected override void Load()
    {
        base.Load();

        var envTexture = textures.Get("environment-sheet");

        for (var i = 0; i < initial_clouds.Length; i++)
        {
            var spec = initial_clouds[i];
            var cloud = new Sprite
            {
                Texture = envTexture,
                TextureCoords = cloud_uv,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
                Position = new Vector2(spec.X, spec.Y),
                Size = new Vector2(80f * spec.Scale, 32f * spec.Scale),
                Color = Color4.WHITE,
                Alpha = 0.92f,
            };
            clouds[i] = cloud;
            Add(cloud);
        }
    }

    public void SetNightMode(bool night)
    {
        var tint = night ? Color4.FromRgba(0x4E5B7CFF) : Color4.WHITE;
        var alpha = night ? 0.55f : 0.92f;
        for (var i = 0; i < clouds.Length; i++)
        {
            var cloud = clouds[i];
            if (cloud is null)
                continue;

            cloud.Color = tint;
            cloud.Alpha = alpha;
        }
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        for (var i = 0; i < clouds.Length; i++)
        {
            var cloud = clouds[i];
            var factor = initial_clouds[i].SpeedFactor;
            cloud.X -= worldSpeed * factor * deltaSeconds;

            if (cloud.X + cloud.Width < -20f)
                cloud.X = AspectScaleContainer.DEFAULT_VIRTUAL_WIDTH + 80f + (i * 45f);
        }
    }

    public void Reset()
    {
        for (var i = 0; i < initial_clouds.Length; i++)
            clouds[i]?.X = initial_clouds[i].X;
    }
}
