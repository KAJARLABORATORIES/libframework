using kajarlabs.Framework.Graphics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Represents a glyph resolved from an <see cref="IFontAtlas"/>, pairing em-normalized <see cref="GlyphMetrics"/>
/// with its backing atlas texture and rendering mode.
/// </summary>
public readonly struct ResolvedGlyph : IEquatable<ResolvedGlyph>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResolvedGlyph"/> struct.
    /// </summary>
    /// <param name="metrics">The em-normalized glyph layout metrics and atlas UV coordinates.</param>
    /// <param name="texture">
    /// The atlas texture containing this glyph, or <see langword="null"/> for non-visual whitespace glyphs.
    /// </param>
    /// <param name="kind">The atlas rendering kind.</param>
    /// <param name="msdfParameters">
    /// MSDF shader parameters required when <paramref name="kind"/> is <see cref="GlyphAtlasKind.Msdf"/> and
    /// <paramref name="texture"/> is non-null.
    /// </param>
    public ResolvedGlyph(
        GlyphMetrics metrics,
        ITexture? texture,
        GlyphAtlasKind kind,
        MsdfRenderParameters msdfParameters = default)
    {
        if (kind is not (GlyphAtlasKind.Rasterized or GlyphAtlasKind.Msdf))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported glyph atlas kind.");

        if (kind == GlyphAtlasKind.Msdf && texture is not null)
            msdfParameters.Validate(nameof(msdfParameters));

        Metrics = metrics;
        Texture = texture;
        Kind = kind;
        MsdfParameters = msdfParameters;
    }

    /// <summary>
    /// Gets the em-normalized glyph layout metrics and UV coordinates.
    /// </summary>
    public GlyphMetrics Metrics { get; }

    /// <summary>
    /// Gets the backing atlas texture, or <see langword="null"/> for whitespace glyphs with no visual bounds.
    /// </summary>
    public ITexture? Texture { get; }

    /// <summary>
    /// Gets how this glyph should be rendered by the renderer.
    /// </summary>
    public GlyphAtlasKind Kind { get; }

    /// <summary>
    /// Gets the MSDF shader parameters when <see cref="Kind"/> is <see cref="GlyphAtlasKind.Msdf"/>.
    /// </summary>
    public MsdfRenderParameters MsdfParameters { get; }

    /// <summary>
    /// Determines whether two <see cref="ResolvedGlyph"/> values are equal.
    /// </summary>
    public static bool operator ==(ResolvedGlyph left, ResolvedGlyph right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="ResolvedGlyph"/> values are not equal.
    /// </summary>
    public static bool operator !=(ResolvedGlyph left, ResolvedGlyph right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(ResolvedGlyph other)
        => Metrics.Equals(other.Metrics)
            && ReferenceEquals(Texture, other.Texture)
            && Kind == other.Kind
            && MsdfParameters.Equals(other.MsdfParameters);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ResolvedGlyph other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Metrics, Texture, Kind, MsdfParameters);
}
