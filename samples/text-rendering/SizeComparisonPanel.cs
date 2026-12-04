using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.TextRendering;

internal sealed class SizeComparisonPanel : Container
{
    public static readonly float[] LADDER_SIZES = [12f, 16f, 24f, 36f, 64f, 96f];

    private readonly string rasterFamily;
    private readonly List<SpriteText> shadowTargets = [];
    private readonly List<Box> rowHighlights = [];
    private SpriteText? interactiveMsdfLabel;
    private SpriteText? interactiveRasterLabel;
    private SpriteText? interactiveHeaderLabel;

    public SizeComparisonPanel(string rasterFamily)
    {
        this.rasterFamily = rasterFamily;
    }

    protected override void Load()
    {
        base.Load();

        var panelBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.10f, 0.13f, 0.19f, 1f),
            Depth = 20f,
        };

        var header = new SpriteText
        {
            Position = new Vector2(16f, 12f),
            Text = "Multi-Size Legibility Ladder: MSDF (Built-in Inter) vs Rasterized (TrueType)",
            Font = FontUsage.DEFAULT.With(size: 15f, weight: "SemiBold"),
            Color = new Color4(0.86f, 0.92f, 1f, 1f),
        };

        var msdfColumnTitle = new SpriteText
        {
            Position = new Vector2(54f, 38f),
            Text = "MSDF Atlas (Inter)",
            Font = FontUsage.DEFAULT.With(size: 13f, weight: "Medium"),
            Color = new Color4(0.35f, 0.85f, 1f, 1f),
        };

        var rasterColumnTitle = new SpriteText
        {
            Position = new Vector2(334f, 38f),
            Text = "Rasterized TTF (InterRaster)",
            Font = FontUsage.DEFAULT.With(size: 13f, weight: "Medium"),
            Color = new Color4(1f, 0.72f, 0.35f, 1f),
        };

        var columnDivider = new Box
        {
            Position = new Vector2(320f, 38f),
            Size = new Vector2(1f, 380f),
            Color = new Color4(0.22f, 0.27f, 0.36f, 1f),
        };

        AddRange([panelBg, header, msdfColumnTitle, rasterColumnTitle, columnDivider]);

        var y = 62f;

        for (var i = 0; i < LADDER_SIZES.Length; i++)
        {
            var size = LADDER_SIZES[i];
            var rowHeight = size switch
            {
                <= 16f => 28f,
                <= 24f => 38f,
                <= 36f => 52f,
                <= 64f => 78f,
                _ => 108f,
            };

            var rowBg = new Box
            {
                Position = new Vector2(10f, y),
                Size = new Vector2(590f, rowHeight - 4f),
                Color = new Color4(0.14f, 0.18f, 0.26f, 0.6f),
                Depth = 10f,
            };
            rowHighlights.Add(rowBg);

            var sizeTag = new SpriteText
            {
                Position = new Vector2(16f, y + ((rowHeight - 16f) * 0.5f)),
                Text = string.Create(CultureInfo.InvariantCulture, $"{size:0}px"),
                Font = FontUsage.DEFAULT.With(size: 12f, weight: "SemiBold", fixedWidth: true),
                Color = new Color4(0.62f, 0.70f, 0.84f, 1f),
            };

            var sampleText = size switch
            {
                <= 16f => "AVATAR To Wa — Áéîõü 0123",
                <= 24f => "AVATAR To Wa 0123",
                <= 36f => "AVATAR To 36",
                <= 64f => "AV 64px",
                _ => "AV 96",
            };

            var msdfText = new SpriteText
            {
                Position = new Vector2(54f, y + 2f),
                Text = sampleText,
                Font = FontUsage.DEFAULT.With(size: size),
                Color = Color4.WHITE,
                ShadowOffset = new Vector2(1f, 2f),
            };

            var rasterText = new SpriteText
            {
                Position = new Vector2(334f, y + 2f),
                Text = sampleText,
                Font = new FontUsage(rasterFamily, size),
                Color = new Color4(1f, 0.96f, 0.88f, 1f),
                ShadowOffset = new Vector2(1f, 2f),
            };

            shadowTargets.Add(msdfText);
            shadowTargets.Add(rasterText);
            AddRange([rowBg, sizeTag, msdfText, rasterText]);

            y += rowHeight;
        }

        // Interactive size comparison strip at the bottom of the left column.
        var interactiveCard = new Container
        {
            Position = new Vector2(10f, 444f),
            Size = new Vector2(590f, 212f),
            Masking = true,
        };

        var interactiveBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.08f, 0.11f, 0.17f, 1f),
            Depth = 15f,
        };

        interactiveHeaderLabel = new SpriteText
        {
            Position = new Vector2(12f, 10f),
            Text = "Selected Size Preview (Up/Down): 36px",
            Font = FontUsage.DEFAULT.With(size: 13f, weight: "SemiBold"),
            Color = new Color4(0.55f, 0.88f, 1f, 1f),
        };

        interactiveMsdfLabel = new SpriteText
        {
            Position = new Vector2(12f, 34f),
            Text = "MSDF: Quick Brown Fox AV To",
            Font = FontUsage.DEFAULT.With(size: 36f),
            Color = Color4.WHITE,
            ShadowOffset = new Vector2(1f, 2f),
        };

        interactiveRasterLabel = new SpriteText
        {
            Position = new Vector2(12f, 118f),
            Text = "TTF: Quick Brown Fox AV To",
            Font = new FontUsage(rasterFamily, 36f),
            Color = new Color4(1f, 0.92f, 0.78f, 1f),
            ShadowOffset = new Vector2(1f, 2f),
        };

        shadowTargets.Add(interactiveMsdfLabel);
        shadowTargets.Add(interactiveRasterLabel);
        interactiveCard.AddRange([interactiveBg, interactiveHeaderLabel, interactiveMsdfLabel, interactiveRasterLabel]);
        Add(interactiveCard);

        SetSelectedSizeIndex(3);
    }

    public void SetSelectedSizeIndex(int index)
    {
        var clamped = Math.Clamp(index, 0, LADDER_SIZES.Length - 1);
        var selectedSize = LADDER_SIZES[clamped];

        for (var i = 0; i < rowHighlights.Count; i++)
        {
            rowHighlights[i].Color = i == clamped
                ? new Color4(0.18f, 0.30f, 0.44f, 0.95f)
                : new Color4(0.14f, 0.18f, 0.26f, 0.55f);
        }

        interactiveHeaderLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Selected Size Preview (Up/Down keys, clipped by Masking=true): {selectedSize:0}px");

        interactiveMsdfLabel?.Font = FontUsage.DEFAULT.With(size: selectedSize);
        interactiveRasterLabel?.Font = new FontUsage(rasterFamily, selectedSize);
    }

    public void SetShadowEnabled(bool enabled)
    {
        for (var i = 0; i < shadowTargets.Count; i++)
            shadowTargets[i].Shadow = enabled;
    }
}
