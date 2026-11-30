using System.Globalization;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Describes a requested font face, point/pixel size, and styling options.
/// </summary>
public readonly record struct FontUsage
{
    /// <summary>
    /// The default font family name used when no family is specified.
    /// </summary>
    public const string DEFAULT_FAMILY = "Inter";

    /// <summary>
    /// The default font size in local coordinate units.
    /// </summary>
    public const float DEFAULT_SIZE = 16f;

    /// <summary>
    /// Gets the default <see cref="FontUsage"/> (<see cref="DEFAULT_FAMILY"/> at size <see cref="DEFAULT_SIZE"/>).
    /// </summary>
    public static readonly FontUsage DEFAULT = new(DEFAULT_FAMILY, DEFAULT_SIZE);

    private readonly string? family;
    private readonly float size;
    private readonly string? weight;

    /// <summary>
    /// Initializes a new instance of the <see cref="FontUsage"/> struct.
    /// </summary>
    /// <param name="family">The font family name (case-insensitive). Cannot be null or whitespace.</param>
    /// <param name="size">The requested font size. Must be finite and positive.</param>
    /// <param name="weight">
    /// Optional weight name (for example, <c>"Regular"</c>, <c>"SemiBold"</c>, <c>"Bold"</c>). Empty or
    /// whitespace-only values are normalized to <see langword="null"/>.
    /// </param>
    /// <param name="italic">Whether an italic face is requested.</param>
    /// <param name="fixedWidth">Whether monospaced/tabular advance layout is requested.</param>
    public FontUsage(
        string family = DEFAULT_FAMILY,
        float size = DEFAULT_SIZE,
        string? weight = null,
        bool italic = false,
        bool fixedWidth = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);

        if (!float.IsFinite(size) || size <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                "Font size must be finite and positive.");
        }

        this.family = family.Trim();
        this.size = size;
        this.weight = normalizeWeight(weight);
        Italic = italic;
        FixedWidth = fixedWidth;
    }

    /// <summary>
    /// Gets the font family name (case-insensitive). Defaults to <see cref="DEFAULT_FAMILY"/> for uninitialized values.
    /// </summary>
    public string Family => family ?? DEFAULT_FAMILY;

    /// <summary>
    /// Gets the requested font size. Defaults to <see cref="DEFAULT_SIZE"/> for uninitialized values.
    /// </summary>
    public float Size => size > 0f ? size : DEFAULT_SIZE;

    /// <summary>
    /// Gets the optional font weight name, or <see langword="null"/> when unspecified.
    /// </summary>
    public string? Weight => weight;

    /// <summary>
    /// Gets a value indicating whether an italic face is requested.
    /// </summary>
    public bool Italic { get; }

    /// <summary>
    /// Gets a value indicating whether fixed-width advance layout is requested.
    /// </summary>
    public bool FixedWidth { get; }

    /// <summary>
    /// Returns a new <see cref="FontUsage"/> with the specified properties overridden.
    /// </summary>
    /// <param name="family">Optional replacement family name, or <see langword="null"/> to preserve <see cref="Family"/>.</param>
    /// <param name="size">Optional replacement size, or <see langword="null"/> to preserve <see cref="Size"/>.</param>
    /// <param name="weight">
    /// Optional replacement weight name. Pass <see langword="null"/> to preserve <see cref="Weight"/>, or
    /// <see cref="string.Empty"/> to clear it back to <see langword="null"/>.
    /// </param>
    /// <param name="italic">Optional replacement italic flag, or <see langword="null"/> to preserve <see cref="Italic"/>.</param>
    /// <param name="fixedWidth">
    /// Optional replacement fixed-width flag, or <see langword="null"/> to preserve <see cref="FixedWidth"/>.
    /// </param>
    public FontUsage With(
        string? family = null,
        float? size = null,
        string? weight = null,
        bool? italic = null,
        bool? fixedWidth = null)
        => new(
            family ?? Family,
            size ?? Size,
            weight is null ? Weight : normalizeWeight(weight),
            italic ?? Italic,
            fixedWidth ?? FixedWidth);

    /// <inheritdoc />
    public bool Equals(FontUsage other)
        => string.Equals(Family, other.Family, StringComparison.OrdinalIgnoreCase)
            && Size.Equals(other.Size)
            && string.Equals(Weight, other.Weight, StringComparison.OrdinalIgnoreCase)
            && Italic == other.Italic
            && FixedWidth == other.FixedWidth;

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Family, StringComparer.OrdinalIgnoreCase);
        hash.Add(Size);
        hash.Add(Weight, StringComparer.OrdinalIgnoreCase);
        hash.Add(Italic);
        hash.Add(FixedWidth);
        return hash.ToHashCode();
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var weightPart = Weight is not null ? $" {Weight}" : string.Empty;
        var italicPart = Italic ? " Italic" : string.Empty;
        var fixedPart = FixedWidth ? " FixedWidth" : string.Empty;
        return string.Create(CultureInfo.InvariantCulture, $"{Family}{weightPart}{italicPart}{fixedPart} {Size:G9}");
    }

    private static string? normalizeWeight(string? weight)
        => string.IsNullOrWhiteSpace(weight) ? null : weight.Trim();
}
