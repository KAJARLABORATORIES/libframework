using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Renders the gradient Day/Night sky, glowing sun, crescent moon, and twinkling stars.
/// </summary>
internal sealed partial class DayNightBackdrop : Container
{
    private static readonly RectangleF day_sky_uv = new(4f / 512f, 0f, 8f / 512f, 128f / 256f);
    private static readonly RectangleF night_sky_uv = new(24f / 512f, 0f, 8f / 512f, 128f / 256f);
    private static readonly RectangleF sun_uv = new(80f / 256f, 0f, 32f / 256f, 32f / 64f);
    private static readonly RectangleF moon_uv = new(112f / 256f, 0f, 32f / 256f, 32f / 64f);
    private static readonly RectangleF star_small_uv = new(144f / 256f, 0f, 16f / 256f, 16f / 64f);
    private static readonly RectangleF star_large_uv = new(160f / 256f, 0f, 16f / 256f, 16f / 64f);

    private static readonly Vector2[] star_positions =
    [
        new(180f, 130f),
        new(420f, 220f),
        new(680f, 105f),
        new(930f, 190f),
        new(1180f, 125f),
        new(1460f, 240f),
        new(1710f, 145f),
        new(310f, 330f),
        new(1050f, 300f),
        new(1590f, 345f),
    ];

    [Resolved]
    private TextureCache textures { get; set; } = null!;

    private readonly Sprite[] stars = new Sprite[star_positions.Length];
    private Sprite daySky = null!;
    private Sprite nightSky = null!;
    private Sprite sun = null!;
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
        var desertTexture = textures.Get("parallax-desert");

        daySky = new Sprite
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Texture = desertTexture,
            TextureCoords = day_sky_uv,
            Sampler = TextureSamplerParameters.LINEAR_CLAMP,
            Color = Color4.WHITE,
            Depth = 20f,
        };

        nightSky = new Sprite
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Texture = desertTexture,
            TextureCoords = night_sky_uv,
            Sampler = TextureSamplerParameters.LINEAR_CLAMP,
            Color = Color4.WHITE,
            Alpha = 0f,
            Depth = 15f,
        };

        sun = new Sprite
        {
            Texture = envTexture,
            TextureCoords = sun_uv,
            Sampler = TextureSamplerParameters.NEAREST_CLAMP,
            Position = new Vector2(1500f, 120f),
            Size = new Vector2(128f, 128f),
            Color = Color4.WHITE,
            Depth = 12f,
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
            Position = new Vector2(1540f, 130f),
            Size = new Vector2(96f, 96f),
            Color = Color4.WHITE,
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
                Color = Color4.WHITE,
                Alpha = 0.85f,
            };
            stars[i] = star;
            nightCelestials.Add(star);
        }

        AddRange([daySky, nightSky, sun, nightCelestials]);
    }

    public void SetNightMode(bool night, bool immediate = false)
    {
        if (nightSky is null || nightCelestials is null || sun is null)
        {
            IsNight = night;
            return;
        }

        if (IsNight == night && !immediate)
            return;

        IsNight = night;
        nightSky.ClearTransforms();
        nightCelestials.ClearTransforms();
        sun.ClearTransforms();

        var nightAlpha = night ? 1f : 0f;
        var sunAlpha = night ? 0f : 1f;

        if (immediate)
        {
            nightSky.Alpha = nightAlpha;
            nightCelestials.Alpha = nightAlpha;
            sun.Alpha = sunAlpha;
        }
        else
        {
            nightSky.FadeTo(nightAlpha, 650.0, Easing.OutCubic);
            nightCelestials.FadeTo(nightAlpha, 650.0, Easing.OutCubic);
            sun.FadeTo(sunAlpha, 550.0, Easing.OutCubic);
        }
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        if (!IsNight && nightCelestials.Alpha <= 0.001f)
            return;

        var moonDrift = worldSpeed * 0.025f * deltaSeconds;
        moon.X -= moonDrift;
        if (moon.X < -100f)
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
