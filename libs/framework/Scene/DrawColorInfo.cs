using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Scene;

/// <summary>
/// Stores accumulated per-corner color and alpha state inherited through a <see cref="Drawable"/> hierarchy.
/// </summary>
public readonly struct DrawColorInfo : IEquatable<DrawColorInfo>
{
    /// <summary>
    /// Gets an opaque white <see cref="DrawColorInfo"/>.
    /// </summary>
    public static readonly DrawColorInfo WHITE = new(ColorInfo.WHITE);

    /// <summary>
    /// Initializes a new instance of the <see cref="DrawColorInfo"/> struct.
    /// </summary>
    public DrawColorInfo(ColorInfo color)
    {
        Color = color;
    }

    /// <summary>
    /// Gets the accumulated per-corner RGBA color.
    /// </summary>
    public ColorInfo Color { get; }

    /// <summary>
    /// Gets a value indicating whether all four corners of <see cref="Color"/> share a single uniform value.
    /// </summary>
    public bool HasSingleColor => Color.HasSingleColor;

    /// <summary>
    /// Determines whether two <see cref="DrawColorInfo"/> values are equal.
    /// </summary>
    public static bool operator ==(DrawColorInfo left, DrawColorInfo right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="DrawColorInfo"/> values are not equal.
    /// </summary>
    public static bool operator !=(DrawColorInfo left, DrawColorInfo right) => !left.Equals(right);

    /// <summary>
    /// Returns a new <see cref="DrawColorInfo"/> combining this color with a child's local <paramref name="localColor"/>
    /// and <paramref name="localAlpha"/>.
    /// </summary>
    public DrawColorInfo Multiply(in ColorInfo localColor, float localAlpha)
        => new(Color * localColor.MultiplyAlpha(localAlpha));

    /// <inheritdoc />
    public bool Equals(DrawColorInfo other) => Color.Equals(other.Color);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DrawColorInfo other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Color.GetHashCode();
}
