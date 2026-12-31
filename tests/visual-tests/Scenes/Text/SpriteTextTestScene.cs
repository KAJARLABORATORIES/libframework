using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.VisualTests.Scenes.Text;

/// <summary>
/// Visual test verifying <see cref="SpriteText"/> typography, bundled Inter MSDF weights,
/// multiline <see cref="SpriteText.MaxWidth"/> wrapping, <see cref="TextAlignment"/>,
/// <see cref="SpriteText.Truncate"/> with custom <see cref="SpriteText.EllipsisString"/>,
/// <see cref="SpriteText.Spacing"/>, <see cref="SpriteText.UseFullGlyphHeight"/>,
/// drop shadows, empty/Unicode edge cases, and <see cref="IFontStore"/> DI resolution.
/// </summary>
[TestScene(Name = "SpriteText & Typography", Group = "Text")]
public sealed partial class SpriteTextTestScene : TestScene
{
    private const string sample_paragraph = "kajarlabs.Framework renders crisp MSDF text with deterministic wrapping, alignment, and NativeAOT safety.";

    [Resolved]
    private IFontStore fontStore = null!;

    private SpriteText? regularHeading;
    private SpriteText? boldHeading;
    private SpriteText? wrappedLeftText;
    private SpriteText? wrappedCentreText;
    private SpriteText? wrappedRightText;
    private SpriteText? truncatedText;
    private SpriteText? spacedText;
    private SpriteText? tightHeightText;
    private SpriteText? fullHeightText;
    private SpriteText? shadowText;
    private SpriteText? emptyText;
    private SpriteText? unicodeText;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteTextTestScene"/> class.
    /// </summary>
    public SpriteTextTestScene()
    {
        AddStep("Build SpriteText typography and edge-case showcase", () =>
        {
            Clear();

            // 1. Weights & sizes showcase (Inter Regular, SemiBold, Bold).
            regularHeading = new SpriteText
            {
                Position = new Vector2(24f, 20f),
                Text = "Inter Regular 20px",
                Font = new FontUsage(size: 20f, weight: "Regular"),
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            var semiBoldHeading = new SpriteText
            {
                Position = new Vector2(240f, 20f),
                Text = "Inter SemiBold 20px",
                Font = new FontUsage(size: 20f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            boldHeading = new SpriteText
            {
                Position = new Vector2(468f, 16f),
                Text = "Inter Bold 26px",
                Font = new FontUsage(size: 26f, weight: "Bold"),
                Color = Color4.FromRgba(0x7EE787FF),
            };

            // 2. Multiline MaxWidth wrapping across Left, Centre, and Right alignments.
            wrappedLeftText = new SpriteText
            {
                Position = new Vector2(24f, 64f),
                Text = sample_paragraph,
                Font = new FontUsage(size: 15f),
                AllowMultiline = true,
                MaxWidth = 210f,
                TextAlignment = TextAlignment.Left,
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            wrappedCentreText = new SpriteText
            {
                Position = new Vector2(256f, 64f),
                Text = sample_paragraph,
                Font = new FontUsage(size: 15f),
                AllowMultiline = true,
                MaxWidth = 210f,
                TextAlignment = TextAlignment.Centre,
                Color = Color4.FromRgba(0xD2A8FFFF),
            };

            wrappedRightText = new SpriteText
            {
                Position = new Vector2(488f, 64f),
                Text = sample_paragraph,
                Font = new FontUsage(size: 15f),
                AllowMultiline = true,
                MaxWidth = 210f,
                TextAlignment = TextAlignment.Right,
                Color = Color4.FromRgba(0xFFA657FF),
            };

            // 3. Single-line Truncate with custom EllipsisString.
            truncatedText = new SpriteText
            {
                Position = new Vector2(24f, 194f),
                Text = "This long single-line label must truncate cleanly within MaxWidth",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                AllowMultiline = false,
                MaxWidth = 240f,
                Truncate = true,
                EllipsisString = "...",
                Color = Color4.FromRgba(0xF778BAFF),
            };

            // 4. Letter/line Spacing + UseFullGlyphHeight comparison.
            spacedText = new SpriteText
            {
                Position = new Vector2(24f, 232f),
                Text = "TRACKING & SPACING",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Spacing = new Vector2(4f, 0f),
                Color = Color4.FromRgba(0x38BDF8FF),
            };

            fullHeightText = new SpriteText
            {
                Position = new Vector2(300f, 194f),
                Text = "FullGlyphHeight",
                Font = new FontUsage(size: 18f),
                UseFullGlyphHeight = true,
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            tightHeightText = new SpriteText
            {
                Position = new Vector2(300f, 232f),
                Text = "TightInkBounds",
                Font = new FontUsage(size: 18f),
                UseFullGlyphHeight = false,
                Color = Color4.FromRgba(0x7EE787FF),
            };

            // 5. Drop shadow with custom offset & color.
            shadowText = new SpriteText
            {
                Position = new Vector2(24f, 272f),
                Text = "Shadowed MSDF Headline",
                Font = new FontUsage(size: 24f, weight: "Bold"),
                Color = Color4.WHITE,
                Shadow = true,
                ShadowColor = Color4.FromRgba(0x0969DACC),
                ShadowOffset = new Vector2(2f, 3f),
            };

            // 6. Edge cases: empty string + accented Unicode glyphs.
            emptyText = new SpriteText
            {
                Position = new Vector2(24f, 314f),
                Text = string.Empty,
                Font = new FontUsage(size: 16f),
            };

            unicodeText = new SpriteText
            {
                Position = new Vector2(360f, 278f),
                Text = "Ação · São Paulo · Café · 100%",
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0xFFD700FF),
            };

            AddRange([
                regularHeading,
                semiBoldHeading,
                boldHeading,
                wrappedLeftText,
                wrappedCentreText,
                wrappedRightText,
                truncatedText,
                spacedText,
                fullHeightText,
                tightHeightText,
                shadowText,
                emptyText,
                unicodeText,
            ]);
        });

        AddSliderStep("Wrap MaxWidth", 100f, 340f, 210f, maxWidth =>
        {
            wrappedLeftText?.MaxWidth = maxWidth;
            wrappedCentreText?.MaxWidth = maxWidth;
            wrappedRightText?.MaxWidth = maxWidth;
        });

        AddSliderStep("Headline zoom scale", 0.75f, 2.5f, 1f, scale =>
        {
            shadowText?.Scale = new Vector2(scale);
        });

        AddToggleStep("Enable truncation", enabled =>
        {
            truncatedText?.Truncate = enabled;
        }, initialValue: true);

        AddToggleStep("Enable headline shadow", enabled =>
        {
            shadowText?.Shadow = enabled;
        }, initialValue: true);

        AddAssert("Resolved FontStore, wrapping, truncation, spacing, and empty-text bounds hold", () =>
        {
            TestAssert.NotNull(fontStore);
            TestAssert.NotNull(regularHeading);
            TestAssert.NotNull(boldHeading);
            TestAssert.NotNull(wrappedLeftText);
            TestAssert.NotNull(wrappedCentreText);
            TestAssert.NotNull(wrappedRightText);
            TestAssert.NotNull(truncatedText);
            TestAssert.NotNull(spacedText);
            TestAssert.NotNull(fullHeightText);
            TestAssert.NotNull(tightHeightText);
            TestAssert.NotNull(emptyText);
            TestAssert.NotNull(unicodeText);

            // Bold 26px headline is taller than Regular 20px headline.
            TestAssert.True(boldHeading.DrawSize.Y > regularHeading.DrawSize.Y);

            // Wrapped paragraph produces multiple lines taller than a single line.
            TestAssert.True(wrappedLeftText.DrawSize.X <= 210.5f);
            TestAssert.True(wrappedLeftText.DrawSize.Y > 36f);
            TestAssert.True(wrappedCentreText.DrawSize.Y > 36f);
            TestAssert.True(wrappedRightText.DrawSize.Y > 36f);

            // Single-line truncation clamps width within MaxWidth.
            TestAssert.True(truncatedText.DrawSize.X <= 240.5f);
            TestAssert.True(truncatedText.DrawSize.X > 0f);

            // Empty string has zero width.
            TestAssert.Equal(0f, emptyText.DrawSize.X);

            // Unicode text produces positive layout bounds.
            TestAssert.True(unicodeText.DrawSize.X > 0f);
            TestAssert.True(unicodeText.DrawSize.Y > 0f);

            // Full glyph height is at least as tall as tight ink bounds.
            TestAssert.True(fullHeightText.DrawSize.Y >= tightHeightText.DrawSize.Y);
        });

        AddStep("Dynamically update spacing and verify text width expands", () =>
        {
            TestAssert.NotNull(spacedText);

            var widthWithTracking = spacedText.DrawSize.X;
            spacedText.Spacing = Vector2.Zero;
            var widthWithoutTracking = spacedText.DrawSize.X;
            spacedText.Spacing = new Vector2(4f, 0f);

            TestAssert.True(widthWithTracking > widthWithoutTracking);
        });
    }
}
