using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Renders the sky backdrop, crescent moon, and twinkling stars with smooth Day/Night transitions.
/// </summary>
internal sealed partial class DayNightBackdrop : Container
{
    private static readonly RectangleF moon_uv = new(64f / 128f, 0f, 24f / 128f, 24f / 64f);
    private static readonly RectangleF star_small_uv = new(88f / 128f, 0f, 16f / 128f, 16f / 64f);
    private static readonly RectangleF star_large_uv = new(104f / 128f, 0f, 16f / 128f, 16f / 64f);

    private static readonly Vector2[] star_positions =
    [
        new(180f, 140f),
        new(420f, 230f),
        new(680f, 110f),
        new(930f, 195f),
        new(1180f, 130f),
        new(1460f, 250f),
        new(1710f, 155f),
        new(310f, 340f),
        new(1050f, 310f),
        new(1590f, 355f),
    ];

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] stars = new Sprite[star_positions.Length];
    private Box daySky = null!;
    private Box nightSky = null!;
    private Container nightCelestials = null!;
    private Sprite moon = null!;

    public DayNightBackdrop()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    public bool IsNight { get; private set; }

    protected override void Load()
    {
        base.Load();

        var envTexture = textures.Get("environment-sheet");

        daySky = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0xF5F6F8FF),
            Depth = 20f,
        };

        nightSky = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x131722FF),
            Alpha = 0f,
            Depth = 15f,
        };

        nightCelestials = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Alpha = 0f,
            Depth = 10f,
        };

        moon = new Sprite
        {
            Texture = envTexture,
            TextureCoords = moon_uv,
            Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            Position = new Vector2(1540f, 140f),
            Size = new Vector2(72f, 72f),
            Color = Color4.FromRgba(0xE8EEF7FF),
        };
        nightCelestials.Add(moon);

        for (var i = 0; i < star_positions.Length; i++)
        {
            var star = new Sprite
            {
                Texture = envTexture,
                TextureCoords = (i & 1) == 0 ? star_small_uv : star_large_uv,
                Sampler = TextureSamplerParameters.NEAREST_CLAMP,
                Position = star_positions[i],
                Size = new Vector2(32f, 32f),
                Color = Color4.FromRgba(0xB8C7E0FF),
                Alpha = 0.75f,
            };
            stars[i] = star;
            nightCelestials.Add(star);
        }

        AddRange([daySky, nightSky, nightCelestials]);
    }

    public void SetNightMode(bool night, bool immediate = false)
    {
        if (nightSky is null || nightCelestials is null)
        {
            IsNight = night;
            return;
        }

        if (IsNight == night && !immediate)
            return;

        IsNight = night;
        nightSky.ClearTransforms();
        nightCelestials.ClearTransforms();

        var targetAlpha = night ? 1f : 0f;
        if (immediate)
        {
            nightSky.Alpha = targetAlpha;
            nightCelestials.Alpha = targetAlpha;
        }
        else
        {
            nightSky.FadeTo(targetAlpha, 650.0, Easing.OutCubic);
            nightCelestials.FadeTo(targetAlpha, 650.0, Easing.OutCubic);
        }
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        if (!IsNight && nightCelestials.Alpha <= 0.001f)
            return;

        var moonDrift = worldSpeed * 0.025f * deltaSeconds;
        moon.X -= moonDrift;
        if (moon.X < -80f)
            moon.X = AspectScaleContainer.DEFAULT_VIRTUAL_WIDTH + 60f;

        var starDrift = worldSpeed * 0.04f * deltaSeconds;
        for (var i = 0; i < stars.Length; i++)
        {
            var star = stars[i];
            star.X -= starDrift;
            if (star.X < -40f)
                star.X = AspectScaleContainer.DEFAULT_VIRTUAL_WIDTH + 30f;
        }
    }
}
