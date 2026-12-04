using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.TextRendering;

internal sealed partial class TextRenderingGame : Game
{
    private const string raster_family_name = "InterRaster";

    private readonly TimeSpan? autoExitAfter;
    private SizeComparisonPanel? sizePanel;
    private AnimatedZoomComparisonCard? zoomCard;
    private LayoutFeaturesPanel? layoutPanel;
    private SpriteText? statusPillLabel;

    private int sizeIndex = 3; // 36px default highlight.
    private int alignmentIndex;
    private int maxWidthIndex = 1; // 380px default.
    private bool shadowEnabled = true;
    private bool animationRunning = true;
    private bool fixedWidthClock = true;
    private double elapsedRunMs;
    private bool exitRequested;

    public TextRenderingGame(TimeSpan? autoExitAfter)
    {
        this.autoExitAfter = autoExitAfter;

        var embeddedFonts = new AssemblyResourceProvider(
            typeof(TextRenderingGame).Assembly,
            "kajarlabs.Framework.Samples.TextRendering.Assets");
        Resources.AddProvider(embeddedFonts, leaveOpen: false);
    }

    protected override void Load()
    {
        _ = Fonts.LoadTrueType(raster_family_name, "Inter-Regular.ttf")
            ?? throw new InvalidOperationException("Failed to load embedded Inter-Regular.ttf rasterized font.");

        var backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.06f, 0.08f, 0.12f, 1f),
            Depth = 30f,
        };

        var bindings = new ShowcaseKeyBindingContainer(this)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var rootContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(20f),
        };

        var titleLabel = new SpriteText
        {
            Position = Vector2.Zero,
            Text = "Text Rendering Showcase — MSDF vs Rasterized",
            Font = FontUsage.DEFAULT.With(size: 24f, weight: "Bold"),
            Color = Color4.WHITE,
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        var controlsLabel = new SpriteText
        {
            Position = new Vector2(0f, 34f),
            Text = "Space: Animate  |  Up/Down: Size  |  A: Align  |  W: MaxWidth  |  S: Shadow  |  F: FixedWidth  |  R: Reset  |  Esc: Exit",
            Font = FontUsage.DEFAULT.With(size: 13f),
            Color = new Color4(0.66f, 0.74f, 0.86f, 1f),
        };

        var statusPill = new AutoSizedTextBadge(
            new Color4(0.14f, 0.20f, 0.30f, 1f),
            new MarginPadding(left: 12f, top: 7f, right: 12f, bottom: 7f),
            string.Empty,
            FontUsage.DEFAULT.With(size: 13f, weight: "SemiBold"),
            new Color4(0.55f, 0.88f, 1f, 1f))
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(0f, 6f),
        };
        statusPillLabel = statusPill.Label;

        sizePanel = new SizeComparisonPanel(raster_family_name)
        {
            Position = new Vector2(0f, 62f),
            Size = new Vector2(610f, 668f),
        };

        zoomCard = new AnimatedZoomComparisonCard(raster_family_name, ToggleAnimation)
        {
            Position = new Vector2(626f, 62f),
            Size = new Vector2(614f, 258f),
        };

        layoutPanel = new LayoutFeaturesPanel
        {
            Position = new Vector2(626f, 332f),
            Size = new Vector2(614f, 398f),
        };

        rootContainer.AddRange([titleLabel, controlsLabel, statusPill, sizePanel, zoomCard, layoutPanel]);
        bindings.Add(rootContainer);
        Root.AddRange([backdrop, bindings]);

        applyState();
        logShowcaseReady(Logger);
    }

    protected override void Update()
    {
        base.Update();

        if (autoExitAfter is not { } limit || exitRequested)
            return;

        elapsedRunMs += Root.ElapsedFrameTime;

        if (elapsedRunMs >= limit.TotalMilliseconds)
        {
            exitRequested = true;
            Exit();
        }
    }

    public void ToggleAnimation()
    {
        animationRunning = !animationRunning;
        zoomCard?.SetAnimationRunning(animationRunning);
        updateStatusLabel();
    }

    public void StepPreviewSize(int delta)
    {
        sizeIndex = Math.Clamp(sizeIndex + delta, 0, SizeComparisonPanel.LADDER_SIZES.Length - 1);
        sizePanel?.SetSelectedSizeIndex(sizeIndex);
        updateStatusLabel();
    }

    public void CycleAlignment()
    {
        alignmentIndex = (alignmentIndex + 1) % 3;
        applyLayoutState();
        updateStatusLabel();
    }

    public void CycleMaxWidth()
    {
        maxWidthIndex = (maxWidthIndex + 1) % LayoutFeaturesPanel.MAX_WIDTH_STEPS.Length;
        applyLayoutState();
        updateStatusLabel();
    }

    public void ToggleShadow()
    {
        shadowEnabled = !shadowEnabled;
        sizePanel?.SetShadowEnabled(shadowEnabled);
        zoomCard?.SetShadowEnabled(shadowEnabled);
        layoutPanel?.SetShadowEnabled(shadowEnabled);
        updateStatusLabel();
    }

    public void ToggleTypographyMode()
    {
        fixedWidthClock = !fixedWidthClock;
        applyLayoutState();
        updateStatusLabel();
    }

    public void ResetShowcase()
    {
        sizeIndex = 3;
        alignmentIndex = 0;
        maxWidthIndex = 1;
        shadowEnabled = true;
        animationRunning = true;
        fixedWidthClock = true;

        applyState();
        zoomCard?.RestartAnimation();
        layoutPanel?.RestartMarquee();
    }

    private void applyState()
    {
        sizePanel?.SetSelectedSizeIndex(sizeIndex);
        sizePanel?.SetShadowEnabled(shadowEnabled);
        zoomCard?.SetShadowEnabled(shadowEnabled);
        zoomCard?.SetAnimationRunning(animationRunning);
        layoutPanel?.SetShadowEnabled(shadowEnabled);
        applyLayoutState();
        updateStatusLabel();
    }

    private void applyLayoutState()
    {
        var alignment = (TextAlignment)alignmentIndex;
        var maxWidth = LayoutFeaturesPanel.MAX_WIDTH_STEPS[maxWidthIndex];
        layoutPanel?.UpdateLayoutOptions(alignment, maxWidth, fixedWidthClock);
    }

    private void updateStatusLabel()
    {
        if (statusPillLabel is null)
            return;

        var selectedSize = SizeComparisonPanel.LADDER_SIZES[sizeIndex];
        var alignment = (TextAlignment)alignmentIndex;
        var maxWidth = LayoutFeaturesPanel.MAX_WIDTH_STEPS[maxWidthIndex];
        var animState = animationRunning ? "On" : "Paused";
        var shadowState = shadowEnabled ? "On" : "Off";

        statusPillLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Size: {selectedSize:0}px  |  Align: {alignment}  |  MaxW: {maxWidth:0}  |  Shadow: {shadowState}  |  Anim: {animState}");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Text rendering showcase ready. Controls: Space=Animate, Up/Down=Size, A=Align, W=MaxWidth, S=Shadow, F=FixedWidth, R=Reset, Esc=Exit.")]
    private static partial void logShowcaseReady(ILogger logger);
}
