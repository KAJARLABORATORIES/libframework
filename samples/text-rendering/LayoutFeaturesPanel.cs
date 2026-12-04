using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.TextRendering;

internal sealed class LayoutFeaturesPanel : Container
{
    public static readonly float[] MAX_WIDTH_STEPS = [240f, 380f, 540f];

    private readonly List<SpriteText> shadowTargets = [];
    private Box? wrapGuideBox;
    private SpriteText? wrapHeaderLabel;
    private SpriteText? wrappedParagraph;
    private Box? truncateGuideBox;
    private SpriteText? truncateDefaultLabel;
    private SpriteText? truncateCustomLabel;
    private SpriteText? truncateStatusBadge;
    private SpriteText? tabularClockLabel;
    private SpriteText? tightHeightBadgeLabel;
    private SpriteText? autoSizeBadgeLabel;
    private SpriteText? marqueeBanner;
    private double elapsedSeconds;
    private int lastDisplayedDecisecond = -1;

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
            Text = "TextBuilder & SpriteText Layout Features",
            Font = FontUsage.DEFAULT.With(size: 15f, weight: "SemiBold"),
            Color = new Color4(0.86f, 0.92f, 1f, 1f),
        };

        // 1. Multi-line word wrap + TextAlignment block.
        wrapHeaderLabel = new SpriteText
        {
            Position = new Vector2(16f, 38f),
            Text = "Word Wrap & Alignment (A: Align, W: MaxWidth)",
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "Medium"),
            Color = new Color4(0.55f, 0.88f, 1f, 1f),
        };

        wrapGuideBox = new Box
        {
            Position = new Vector2(16f, 58f),
            Size = new Vector2(380f, 92f),
            Color = new Color4(0.14f, 0.18f, 0.27f, 0.85f),
            Depth = 10f,
        };

        wrappedParagraph = new SpriteText
        {
            Position = new Vector2(22f, 64f),
            Text = "kajarlabs.Framework lays out Rune-safe text with pairwise kerning (AVATAR, To, Wa), word wrapping, and zero per-frame allocations.",
            Font = FontUsage.DEFAULT.With(size: 14f),
            AllowMultiline = true,
            MaxWidth = 368f,
            Width = 368f,
            TextAlignment = TextAlignment.Left,
            Color = new Color4(0.92f, 0.95f, 1f, 1f),
            ShadowOffset = new Vector2(1f, 1.5f),
        };

        // 2. Single-line Truncate + EllipsisString block.
        var truncateTitle = new SpriteText
        {
            Position = new Vector2(16f, 158f),
            Text = "Single-Line Truncation & Custom Ellipsis (W cycles width)",
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "Medium"),
            Color = new Color4(0.98f, 0.78f, 0.42f, 1f),
        };

        truncateGuideBox = new Box
        {
            Position = new Vector2(16f, 178f),
            Size = new Vector2(380f, 54f),
            Color = new Color4(0.14f, 0.18f, 0.27f, 0.85f),
            Depth = 10f,
        };

        truncateDefaultLabel = new SpriteText
        {
            Position = new Vector2(22f, 184f),
            Text = "Default Unicode ellipsis truncates smoothly when exceeding MaxWidth limits.",
            Font = FontUsage.DEFAULT.With(size: 14f),
            Truncate = true,
            MaxWidth = 368f,
            Color = Color4.WHITE,
            ShadowOffset = new Vector2(1f, 1.5f),
        };

        truncateCustomLabel = new SpriteText
        {
            Position = new Vector2(22f, 206f),
            Text = "Custom ASCII ellipsis (...) also honors exact glyph widths and kerning.",
            Font = FontUsage.DEFAULT.With(size: 14f),
            Truncate = true,
            EllipsisString = "...",
            MaxWidth = 368f,
            Color = new Color4(0.76f, 0.88f, 1f, 0.90f),
            ShadowOffset = new Vector2(1f, 1.5f),
        };

        truncateStatusBadge = new SpriteText
        {
            Position = new Vector2(412f, 194f),
            Text = "IsTruncated: true",
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "SemiBold"),
            Color = new Color4(0.98f, 0.78f, 0.42f, 1f),
        };

        // 3. AutoSizeAxes pills + FixedWidth tabular timer + UseFullGlyphHeight + Color/Alpha tinting.
        var badgesTitle = new SpriteText
        {
            Position = new Vector2(16f, 242f),
            Text = "Container AutoSizeAxes, FixedWidth Tabular Digits & Tint/Alpha (F toggles)",
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "Medium"),
            Color = new Color4(0.56f, 0.94f, 0.68f, 1f),
        };

        var timerPill = createAutoSizedPill(
            new Vector2(16f, 264f),
            new Color4(0.14f, 0.28f, 0.24f, 1f),
            "00:00.0",
            FontUsage.DEFAULT.With(size: 18f, weight: "SemiBold", fixedWidth: true),
            new Color4(0.56f, 0.96f, 0.72f, 1f),
            useFullGlyphHeight: true,
            out tabularClockLabel);

        var tightPill = createAutoSizedPill(
            new Vector2(150f, 264f),
            new Color4(0.28f, 0.18f, 0.34f, 1f),
            "TIGHT BOUNDS",
            FontUsage.DEFAULT.With(size: 15f, weight: "Bold"),
            new Color4(0.94f, 0.72f, 1f, 1f),
            useFullGlyphHeight: false,
            out tightHeightBadgeLabel);
        tightHeightBadgeLabel.Spacing = new Vector2(1.5f, 0f);

        var tintedPill = createAutoSizedPill(
            new Vector2(334f, 264f),
            new Color4(0.26f, 0.19f, 0.12f, 0.85f),
            "AutoSize Pill (Alpha 0.85)",
            FontUsage.DEFAULT.With(size: 14f, weight: "Medium"),
            new Color4(1f, 0.84f, 0.45f, 0.85f),
            useFullGlyphHeight: true,
            out autoSizeBadgeLabel);

        // 4. Masking=true scissor-clipped scrolling marquee banner.
        var maskTitle = new SpriteText
        {
            Position = new Vector2(16f, 314f),
            Text = "Container Masking (Scissor Clipping) + Animated SpriteText",
            Font = FontUsage.DEFAULT.With(size: 12f, weight: "Medium"),
            Color = new Color4(0.82f, 0.70f, 1f, 1f),
        };

        var maskedStrip = new Container
        {
            Position = new Vector2(16f, 334f),
            Size = new Vector2(582f, 44f),
            Masking = true,
        };

        var maskedBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.07f, 0.09f, 0.14f, 1f),
            Depth = 10f,
        };

        marqueeBanner = new SpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Position = new Vector2(582f, 0f),
            Text = "Single Draw Call Per Atlas  •  Triple-Buffered SpriteTextDrawNode  •  Zero Steady-State Allocations  •  NativeAOT Compatible",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "Medium"),
            Color = new Color4(0.76f, 0.86f, 1f, 1f),
            ShadowOffset = new Vector2(1f, 2f),
        };

        maskedStrip.AddRange([maskedBg, marqueeBanner]);

        shadowTargets.Add(wrappedParagraph);
        shadowTargets.Add(truncateDefaultLabel);
        shadowTargets.Add(truncateCustomLabel);
        shadowTargets.Add(tabularClockLabel);
        shadowTargets.Add(tightHeightBadgeLabel);
        shadowTargets.Add(autoSizeBadgeLabel);
        shadowTargets.Add(marqueeBanner);

        AddRange([
            bg,
            title,
            wrapHeaderLabel,
            wrapGuideBox,
            wrappedParagraph,
            truncateTitle,
            truncateGuideBox,
            truncateDefaultLabel,
            truncateCustomLabel,
            truncateStatusBadge,
            badgesTitle,
            timerPill,
            tightPill,
            tintedPill,
            maskTitle,
            maskedStrip,
        ]);

        RestartMarquee();
        UpdateLayoutOptions(TextAlignment.Left, MAX_WIDTH_STEPS[1], fixedWidthClock: true);
    }

    protected override void Update()
    {
        base.Update();

        elapsedSeconds += ElapsedFrameTime * 0.001;
        var deciseconds = (int)(elapsedSeconds * 10.0);

        if (deciseconds != lastDisplayedDecisecond && tabularClockLabel is not null)
        {
            lastDisplayedDecisecond = deciseconds;
            var totalSeconds = deciseconds / 10;
            var minutes = totalSeconds / 60;
            var seconds = totalSeconds % 60;
            var tenths = deciseconds % 10;
            tabularClockLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{minutes:00}:{seconds:00}.{tenths:0}");
        }
    }

    public void UpdateLayoutOptions(TextAlignment alignment, float maxWidth, bool fixedWidthClock)
    {
        var innerWidth = MathF.Max(80f, maxWidth - 12f);

        wrapGuideBox?.Width = maxWidth;

        if (wrappedParagraph is not null)
        {
            wrappedParagraph.MaxWidth = innerWidth;
            wrappedParagraph.Width = innerWidth;
            wrappedParagraph.TextAlignment = alignment;
        }

        wrapHeaderLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Word Wrap & Alignment (A: {alignment}, W: MaxWidth={maxWidth:0}px)");

        truncateGuideBox?.Width = maxWidth;
        truncateDefaultLabel?.MaxWidth = innerWidth;
        truncateCustomLabel?.MaxWidth = innerWidth;

        if (truncateStatusBadge is not null && truncateDefaultLabel is not null)
        {
            truncateStatusBadge.Position = new Vector2(MathF.Min(maxWidth + 24f, 470f), 194f);
            truncateStatusBadge.Text = truncateDefaultLabel.IsTruncated ? "Truncated: Yes" : "Truncated: No";
        }

        tabularClockLabel?.Font = FontUsage.DEFAULT.With(size: 18f, weight: "SemiBold", fixedWidth: fixedWidthClock);

        if (tightHeightBadgeLabel is not null)
        {
            tightHeightBadgeLabel.UseFullGlyphHeight = !fixedWidthClock;
            tightHeightBadgeLabel.Text = fixedWidthClock ? "TIGHT BOUNDS" : "FULL HEIGHT";
        }

        autoSizeBadgeLabel?.Text = fixedWidthClock ? "FixedWidth: ON" : "FixedWidth: OFF";
    }

    public void SetShadowEnabled(bool enabled)
    {
        for (var i = 0; i < shadowTargets.Count; i++)
            shadowTargets[i].Shadow = enabled;
    }

    public void RestartMarquee()
    {
        if (marqueeBanner is null)
            return;

        marqueeBanner.ClearTransforms();
        marqueeBanner.Position = new Vector2(582f, 0f);
        marqueeBanner.MoveTo(new Vector2(-920f, 0f), 14000.0)
                     .Then()
                     .MoveTo(new Vector2(582f, 0f), 0.0)
                     .Loop();
    }

    private static AutoSizedTextBadge createAutoSizedPill(
        Vector2 position,
        Color4 background,
        string text,
        FontUsage font,
        Color4 textColor,
        bool useFullGlyphHeight,
        out SpriteText label)
    {
        var badge = new AutoSizedTextBadge(
            background,
            new MarginPadding(left: 10f, top: 6f, right: 10f, bottom: 6f),
            text,
            font,
            textColor,
            useFullGlyphHeight)
        {
            Position = position,
        };

        label = badge.Label;
        return badge;
    }
}
