using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.TextRendering;

internal sealed class AnimatedZoomComparisonCard : Container
{
    private readonly string rasterFamily;
    private readonly Action onToggleRequested;

    private SpriteText? msdfAnimated;
    private SpriteText? rasterAnimated;
    private SpriteText? subtitleLabel;
    private bool animationRunning = true;

    public AnimatedZoomComparisonCard(string rasterFamily, Action onToggleRequested)
    {
        this.rasterFamily = rasterFamily;
        this.onToggleRequested = onToggleRequested;
    }

    public override bool HandlePositionalInput => true;

    protected override void Load()
    {
        base.Load();

        var bg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.10f, 0.13f, 0.19f, 1f),
            Depth = 20f,
        };

        var title = new SpriteText
        {
            Position = new Vector2(16f, 12f),
            Text = "Animated Scale & Rotation (16px Base Scaled 1x -> 4.2x via Transforms)",
            Font = FontUsage.DEFAULT.With(size: 15f, weight: "SemiBold"),
            Color = new Color4(0.86f, 0.92f, 1f, 1f),
        };

        subtitleLabel = new SpriteText
        {
            Position = new Vector2(16f, 34f),
            Text = "Click card or press Space to pause/resume — compare MSDF sharp edges vs upscaled bitmap",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.64f, 0.72f, 0.84f, 1f),
        };

        var msdfViewport = createZoomViewport(
            new Vector2(14f, 58f),
            "MSDF (Inter 16px)",
            new Color4(0.35f, 0.85f, 1f, 1f),
            FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            out msdfAnimated);

        var rasterViewport = createZoomViewport(
            new Vector2(314f, 58f),
            "Rasterized (InterRaster 16px)",
            new Color4(1f, 0.72f, 0.35f, 1f),
            new FontUsage(rasterFamily, 16f),
            out rasterAnimated);

        AddRange([bg, title, subtitleLabel, msdfViewport, rasterViewport]);
        RestartAnimation();
    }

    public void SetShadowEnabled(bool enabled)
    {
        msdfAnimated?.Shadow = enabled;
        rasterAnimated?.Shadow = enabled;
    }

    public void SetAnimationRunning(bool running)
    {
        if (animationRunning == running)
            return;

        animationRunning = running;

        if (animationRunning)
        {
            RestartAnimation();
        }
        else
        {
            msdfAnimated?.ClearTransforms();
            rasterAnimated?.ClearTransforms();
        }

        subtitleLabel?.Text = animationRunning
            ? "Click card or press Space to pause/resume — compare MSDF sharp edges vs upscaled bitmap"
            : "Animation paused (Space or click to resume) — inspect edge crispness side-by-side";
    }

    public void RestartAnimation()
    {
        animationRunning = true;
        startTransformLoop(msdfAnimated);
        startTransformLoop(rasterAnimated);

        subtitleLabel?.Text = "Click card or press Space to pause/resume — compare MSDF sharp edges vs upscaled bitmap";
    }

    protected override bool OnClick(ClickEvent e)
    {
        onToggleRequested();
        return true;
    }

    private static Container createZoomViewport(
        Vector2 position,
        string caption,
        Color4 accent,
        FontUsage font,
        out SpriteText animatedLabel)
    {
        var viewport = new Container
        {
            Position = position,
            Size = new Vector2(286f, 186f),
            Masking = true,
        };

        var cardBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.07f, 0.09f, 0.14f, 1f),
            Depth = 10f,
        };

        var accentBar = new Box
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 3f),
            Color = accent,
            Depth = -5f,
        };

        var captionLabel = new SpriteText
        {
            Position = new Vector2(10f, 10f),
            Text = caption,
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "SemiBold"),
            Color = accent,
        };

        animatedLabel = new SpriteText
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Position = new Vector2(0f, 10f),
            Text = "Sharp AV",
            Font = font,
            Color = Color4.WHITE,
            ShadowOffset = new Vector2(1f, 1.5f),
        };

        viewport.AddRange([cardBg, accentBar, captionLabel, animatedLabel]);
        return viewport;
    }

    private static void startTransformLoop(SpriteText? target)
    {
        if (target is null)
            return;

        target.ClearTransforms();
        target.Scale = Vector2.One;
        target.Rotation = -8f;

        target.ScaleTo(new Vector2(4.2f, 4.2f), 2200.0, Easing.InOutSine)
              .Then()
              .ScaleTo(Vector2.One, 2200.0, Easing.InOutSine)
              .Loop();

        target.RotateTo(8f, 2200.0, Easing.InOutSine)
              .Then()
              .RotateTo(-8f, 2200.0, Easing.InOutSine)
              .Loop();
    }
}
