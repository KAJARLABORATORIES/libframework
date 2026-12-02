using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Represents a packed rectangular sub-region inside a <see cref="TextureAtlas"/>, pairing its backing GPU page
/// texture with pixel bounds and normalized UV coordinates.
/// </summary>
public readonly struct TextureAtlasRegion : IEquatable<TextureAtlasRegion>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TextureAtlasRegion"/> struct.
    /// </summary>
    /// <param name="pageIndex">The zero-based atlas page index containing this region.</param>
    /// <param name="texture">The backing GPU texture for <paramref name="pageIndex"/>.</param>
    /// <param name="bounds">The inner pixel rectangle of this region (excluding transparent gutter padding).</param>
    /// <param name="textureCoords">The normalized <c>[0, 1]</c> UV rectangle corresponding to <paramref name="bounds"/>.</param>
    public TextureAtlasRegion(
        int pageIndex,
        ITexture texture,
        RectangleI bounds,
        RectangleF textureCoords)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentNullException.ThrowIfNull(texture);

        PageIndex = pageIndex;
        Texture = texture;
        Bounds = bounds;
        TextureCoords = textureCoords;
    }

    /// <summary>
    /// Gets the zero-based page index containing this region.
    /// </summary>
    public int PageIndex { get; }

    /// <summary>
    /// Gets the backing GPU texture of the atlas page containing this region.
    /// </summary>
    public ITexture Texture { get; }

    /// <summary>
    /// Gets the inner pixel bounds of this region within its page (excluding any surrounding gutter padding).
    /// </summary>
    public RectangleI Bounds { get; }

    /// <summary>
    /// Gets the normalized <c>[0, 1]</c> UV coordinates corresponding to <see cref="Bounds"/> (top-left origin).
    /// </summary>
    public RectangleF TextureCoords { get; }

    /// <summary>
    /// Determines whether two <see cref="TextureAtlasRegion"/> values are equal.
    /// </summary>
    public static bool operator ==(TextureAtlasRegion left, TextureAtlasRegion right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="TextureAtlasRegion"/> values are not equal.
    /// </summary>
    public static bool operator !=(TextureAtlasRegion left, TextureAtlasRegion right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(TextureAtlasRegion other)
        => PageIndex == other.PageIndex
            && ReferenceEquals(Texture, other.Texture)
            && Bounds.Equals(other.Bounds)
            && TextureCoords.Equals(other.TextureCoords);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TextureAtlasRegion other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(PageIndex, Texture, Bounds, TextureCoords);
}
