using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Describes the normalized UV coordinates and em-normalized layout metrics of a single glyph in an atlas.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct GlyphMetrics : IEquatable<GlyphMetrics>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphMetrics"/> struct.
    /// </summary>
    /// <param name="textureCoords">Normalized <c>[0, 1]</c> UV rectangle within the atlas texture (top-left origin).</param>
    /// <param name="offset">Bearing offset from <c>(penX, baseline)</c> in em units (<c>+Y</c> downward).</param>
    /// <param name="size">Glyph quad width and height in em units (both components non-negative).</param>
    /// <param name="xAdvance">Horizontal pen advance in em units.</param>
    /// <param name="pageIndex">Zero-based atlas page index containing this glyph.</param>
    public GlyphMetrics(
        RectangleF textureCoords,
        Vector2 offset,
        Vector2 size,
        float xAdvance,
        int pageIndex = 0)
    {
        validateFinite(textureCoords.X, nameof(textureCoords));
        validateFinite(textureCoords.Y, nameof(textureCoords));
        validateFinite(textureCoords.Width, nameof(textureCoords));
        validateFinite(textureCoords.Height, nameof(textureCoords));

        if (textureCoords.Width < 0f || textureCoords.Height < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(textureCoords),
                textureCoords,
                "Glyph texture coordinate dimensions cannot be negative.");
        }

        validateFinite(offset.X, nameof(offset));
        validateFinite(offset.Y, nameof(offset));
        validateFinite(size.X, nameof(size));
        validateFinite(size.Y, nameof(size));

        if (size.X < 0f || size.Y < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                "Glyph size components cannot be negative.");
        }

        validateFinite(xAdvance, nameof(xAdvance));
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);

        TextureCoords = new RectangleF(
            normalizeZero(textureCoords.X),
            normalizeZero(textureCoords.Y),
            normalizeZero(textureCoords.Width),
            normalizeZero(textureCoords.Height));
        Offset = new Vector2(normalizeZero(offset.X), normalizeZero(offset.Y));
        Size = new Vector2(normalizeZero(size.X), normalizeZero(size.Y));
        XAdvance = normalizeZero(xAdvance);
        PageIndex = pageIndex;
    }

    /// <summary>
    /// Gets the normalized <c>[0, 1]</c> UV rectangle within the atlas page texture (top-left origin).
    /// </summary>
    public RectangleF TextureCoords { get; }

    /// <summary>
    /// Gets the bearing offset from <c>(penX, baseline)</c> in em units (<c>+Y</c> downward).
    /// </summary>
    public Vector2 Offset { get; }

    /// <summary>
    /// Gets the glyph quad size in em units.
    /// </summary>
    public Vector2 Size { get; }

    /// <summary>
    /// Gets the horizontal pen advance in em units.
    /// </summary>
    public float XAdvance { get; }

    /// <summary>
    /// Gets the zero-based atlas texture page index.
    /// </summary>
    public int PageIndex { get; }

    /// <summary>
    /// Gets a value indicating whether this glyph has non-empty visual geometry to draw.
    /// </summary>
    public bool HasVisualBounds => !TextureCoords.IsEmpty && Size.X > 0f && Size.Y > 0f;

    /// <summary>
    /// Determines whether two <see cref="GlyphMetrics"/> values are equal.
    /// </summary>
    public static bool operator ==(GlyphMetrics left, GlyphMetrics right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="GlyphMetrics"/> values are not equal.
    /// </summary>
    public static bool operator !=(GlyphMetrics left, GlyphMetrics right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(GlyphMetrics other)
        => TextureCoords.Equals(other.TextureCoords)
            && normalizeZero(Offset.X).Equals(normalizeZero(other.Offset.X))
            && normalizeZero(Offset.Y).Equals(normalizeZero(other.Offset.Y))
            && normalizeZero(Size.X).Equals(normalizeZero(other.Size.X))
            && normalizeZero(Size.Y).Equals(normalizeZero(other.Size.Y))
            && normalizeZero(XAdvance).Equals(normalizeZero(other.XAdvance))
            && PageIndex == other.PageIndex;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is GlyphMetrics other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(
            TextureCoords,
            normalizeZero(Offset.X),
            normalizeZero(Offset.Y),
            normalizeZero(Size.X),
            normalizeZero(Size.Y),
            normalizeZero(XAdvance),
            PageIndex);

    /// <inheritdoc />
    public override string ToString()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"GlyphMetrics(Offset=({Offset.X:G9}, {Offset.Y:G9}), Size=({Size.X:G9}, {Size.Y:G9}), XAdvance={XAdvance:G9}, Page={PageIndex})");

    private static void validateFinite(float value, string paramName)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Glyph metric values must be finite.");
    }

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
