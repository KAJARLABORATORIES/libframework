using System.Globalization;
using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Describes vertical typographic metrics for a font face, normalized to em units (<c>1.0</c> equals the font size).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct FontMetrics
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FontMetrics"/> struct.
    /// </summary>
    /// <param name="ascender">Distance from the baseline to the top of the ascent in em units. Must be finite and positive.</param>
    /// <param name="descender">Distance from the baseline to the bottom of the descent in em units. Must be finite and non-positive.</param>
    /// <param name="lineHeight">Recommended baseline-to-baseline line advance in em units. Must be finite and positive.</param>
    /// <param name="underlinePosition">Baseline-relative underline offset in em units. Must be finite.</param>
    /// <param name="underlineThickness">Underline stroke thickness in em units. Must be finite and non-negative.</param>
    public FontMetrics(
        float ascender,
        float descender,
        float lineHeight,
        float underlinePosition = 0f,
        float underlineThickness = 0f)
    {
        if (!float.IsFinite(ascender) || ascender <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ascender),
                ascender,
                "Font ascender must be finite and positive.");
        }

        if (!float.IsFinite(descender) || descender > 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(descender),
                descender,
                "Font descender must be finite and non-positive.");
        }

        if (!float.IsFinite(lineHeight) || lineHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(lineHeight),
                lineHeight,
                "Font line height must be finite and positive.");
        }

        if (!float.IsFinite(underlinePosition))
        {
            throw new ArgumentOutOfRangeException(
                nameof(underlinePosition),
                underlinePosition,
                "Font underline position must be finite.");
        }

        if (!float.IsFinite(underlineThickness) || underlineThickness < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(underlineThickness),
                underlineThickness,
                "Font underline thickness must be finite and non-negative.");
        }

        Ascender = ascender;
        Descender = normalizeZero(descender);
        LineHeight = lineHeight;
        UnderlinePosition = normalizeZero(underlinePosition);
        UnderlineThickness = normalizeZero(underlineThickness);
    }

    /// <summary>
    /// Gets the distance from the baseline to the top of the ascent in em units (positive).
    /// </summary>
    public float Ascender { get; }

    /// <summary>
    /// Gets the distance from the baseline to the bottom of the descent in em units (zero or negative).
    /// </summary>
    public float Descender { get; }

    /// <summary>
    /// Gets the recommended baseline-to-baseline line height in em units (positive).
    /// </summary>
    public float LineHeight { get; }

    /// <summary>
    /// Gets the underline position relative to the baseline in em units.
    /// </summary>
    public float UnderlinePosition { get; }

    /// <summary>
    /// Gets the underline stroke thickness in em units (non-negative).
    /// </summary>
    public float UnderlineThickness { get; }

    /// <inheritdoc />
    public override string ToString()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"FontMetrics(Ascender={Ascender:G9}, Descender={Descender:G9}, LineHeight={LineHeight:G9})");

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
