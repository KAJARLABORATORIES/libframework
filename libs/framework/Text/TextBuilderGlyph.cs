using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Represents a single positioned visual glyph produced by <see cref="TextBuilder"/>, ready for batched rendering.
/// </summary>
public readonly struct TextBuilderGlyph : IEquatable<TextBuilderGlyph>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TextBuilderGlyph"/> struct.
    /// </summary>
    /// <param name="drawRectangle">Local quad bounds of the glyph in layout coordinates (<c>+Y</c> downward).</param>
    /// <param name="textureCoords">Normalized <c>[0, 1]</c> UV rectangle within <paramref name="texture"/>.</param>
    /// <param name="texture">The atlas texture backing this glyph.</param>
    /// <param name="atlasKind">The rendering mode of the backing atlas.</param>
    /// <param name="msdfParameters">MSDF shader parameters when <paramref name="atlasKind"/> is <see cref="GlyphAtlasKind.Msdf"/>.</param>
    /// <param name="sourceCharIndex">Zero-based UTF-16 character index in the source text span.</param>
    /// <param name="lineIndex">Zero-based line index on which this glyph was placed.</param>
    public TextBuilderGlyph(
        RectangleF drawRectangle,
        RectangleF textureCoords,
        ITexture texture,
        GlyphAtlasKind atlasKind,
        MsdfRenderParameters msdfParameters,
        int sourceCharIndex,
        int lineIndex)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceCharIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(lineIndex);

        if (atlasKind is not (GlyphAtlasKind.Rasterized or GlyphAtlasKind.Msdf))
            throw new ArgumentOutOfRangeException(nameof(atlasKind), atlasKind, "Unsupported glyph atlas kind.");

        if (atlasKind == GlyphAtlasKind.Msdf)
            msdfParameters.Validate(nameof(msdfParameters));

        DrawRectangle = drawRectangle;
        TextureCoords = textureCoords;
        Texture = texture;
        AtlasKind = atlasKind;
        MsdfParameters = msdfParameters;
        SourceCharIndex = sourceCharIndex;
        LineIndex = lineIndex;
    }

    /// <summary>
    /// Gets the local bounding rectangle of the glyph in layout coordinates (<c>+Y</c> downward).
    /// </summary>
    public RectangleF DrawRectangle { get; }

    /// <summary>
    /// Gets the normalized <c>[0, 1]</c> UV rectangle within <see cref="Texture"/>.
    /// </summary>
    public RectangleF TextureCoords { get; }

    /// <summary>
    /// Gets the backing GPU atlas texture containing this glyph.
    /// </summary>
    public ITexture Texture { get; }

    /// <summary>
    /// Gets the rendering mode of the backing atlas.
    /// </summary>
    public GlyphAtlasKind AtlasKind { get; }

    /// <summary>
    /// Gets the MSDF shader parameters when <see cref="AtlasKind"/> is <see cref="GlyphAtlasKind.Msdf"/>.
    /// </summary>
    public MsdfRenderParameters MsdfParameters { get; }

    /// <summary>
    /// Gets the zero-based UTF-16 character index in the source text span.
    /// </summary>
    public int SourceCharIndex { get; }

    /// <summary>
    /// Gets the zero-based line index on which this glyph was placed.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>
    /// Determines whether two <see cref="TextBuilderGlyph"/> values are equal.
    /// </summary>
    public static bool operator ==(TextBuilderGlyph left, TextBuilderGlyph right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="TextBuilderGlyph"/> values are not equal.
    /// </summary>
    public static bool operator !=(TextBuilderGlyph left, TextBuilderGlyph right) => !left.Equals(right);

    /// <summary>
    /// Returns a copy of this glyph translated by (<paramref name="deltaX"/>, <paramref name="deltaY"/>) on
    /// <paramref name="lineIndex"/>.
    /// </summary>
    internal TextBuilderGlyph WithOffset(float deltaX, float deltaY, int lineIndex)
    {
        var rect = DrawRectangle;
        var shifted = new RectangleF(rect.X + deltaX, rect.Y + deltaY, rect.Width, rect.Height);
        return new TextBuilderGlyph(shifted, TextureCoords, Texture, AtlasKind, MsdfParameters, SourceCharIndex, lineIndex);
    }

    /// <inheritdoc />
    public bool Equals(TextBuilderGlyph other)
        => DrawRectangle.Equals(other.DrawRectangle)
            && TextureCoords.Equals(other.TextureCoords)
            && ReferenceEquals(Texture, other.Texture)
            && AtlasKind == other.AtlasKind
            && MsdfParameters.Equals(other.MsdfParameters)
            && SourceCharIndex == other.SourceCharIndex
            && LineIndex == other.LineIndex;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TextBuilderGlyph other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(DrawRectangle, TextureCoords, Texture, AtlasKind, MsdfParameters, SourceCharIndex, LineIndex);
}
