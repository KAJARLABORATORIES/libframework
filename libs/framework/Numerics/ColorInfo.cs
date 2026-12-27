using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Numerics;

/// <summary>
/// Represents per-corner RGBA colors across a 2D quadrilateral, supporting uniform tinting
/// as well as horizontal, vertical, and arbitrary four-corner gradients.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct ColorInfo : IEquatable<ColorInfo>
{
    /// <summary>
    /// Gets an opaque white uniform <see cref="ColorInfo"/>.
    /// </summary>
    public static readonly ColorInfo WHITE = SingleColor(Color4.WHITE);

    /// <summary>
    /// The top-left corner color.
    /// </summary>
    public readonly Color4 TopLeft;

    /// <summary>
    /// The top-right corner color.
    /// </summary>
    public readonly Color4 TopRight;

    /// <summary>
    /// The bottom-right corner color.
    /// </summary>
    public readonly Color4 BottomRight;

    /// <summary>
    /// The bottom-left corner color.
    /// </summary>
    public readonly Color4 BottomLeft;

    /// <summary>
    /// Initializes a new instance of the <see cref="ColorInfo"/> struct with a uniform color across all four corners.
    /// </summary>
    /// <param name="singleColor">The color assigned to all four corners.</param>
    public ColorInfo(Color4 singleColor)
        : this(singleColor, singleColor, singleColor, singleColor)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ColorInfo"/> struct with explicit per-corner colors in clockwise order.
    /// </summary>
    /// <param name="topLeft">The top-left corner color.</param>
    /// <param name="topRight">The top-right corner color.</param>
    /// <param name="bottomRight">The bottom-right corner color.</param>
    /// <param name="bottomLeft">The bottom-left corner color.</param>
    public ColorInfo(Color4 topLeft, Color4 topRight, Color4 bottomRight, Color4 bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
    }

    /// <summary>
    /// Gets a value indicating whether all four corners have the exact same <see cref="Color4"/> value.
    /// </summary>
    public bool HasSingleColor
        => TopLeft.Equals(TopRight) && TopLeft.Equals(BottomRight) && TopLeft.Equals(BottomLeft);

    /// <summary>
    /// Gets the component-wise arithmetic mean of all four corner colors.
    /// </summary>
    public Color4 AverageColor
        => HasSingleColor
            ? TopLeft
            : new Color4(
                (TopLeft.R + TopRight.R + BottomRight.R + BottomLeft.R) * 0.25f,
                (TopLeft.G + TopRight.G + BottomRight.G + BottomLeft.G) * 0.25f,
                (TopLeft.B + TopRight.B + BottomRight.B + BottomLeft.B) * 0.25f,
                (TopLeft.A + TopRight.A + BottomRight.A + BottomLeft.A) * 0.25f);

    /// <summary>
    /// Implicitly converts a uniform <see cref="Color4"/> into a single-color <see cref="ColorInfo"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator ColorInfo(Color4 color) => SingleColor(color);

    /// <summary>
    /// Creates a uniform <see cref="ColorInfo"/> with the same color at all four corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo SingleColor(Color4 color) => new(color, color, color, color);

    /// <summary>
    /// Creates a horizontal linear gradient from <paramref name="left"/> to <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo HorizontalGradient(Color4 left, Color4 right)
        => new(left, right, right, left);

    /// <summary>
    /// Creates a vertical linear gradient from <paramref name="top"/> to <paramref name="bottom"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo VerticalGradient(Color4 top, Color4 bottom)
        => new(top, top, bottom, bottom);

    /// <summary>
    /// Linearly interpolates each corner between <paramref name="a"/> and <paramref name="b"/> without clamping <paramref name="t"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo Lerp(in ColorInfo a, in ColorInfo b, float t)
        => new(
            Color4.Lerp(a.TopLeft, b.TopLeft, t),
            Color4.Lerp(a.TopRight, b.TopRight, t),
            Color4.Lerp(a.BottomRight, b.BottomRight, t),
            Color4.Lerp(a.BottomLeft, b.BottomLeft, t));

    /// <summary>
    /// Multiplies two <see cref="ColorInfo"/> values corner-by-corner and component-wise.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo operator *(ColorInfo left, ColorInfo right)
        => new(
            left.TopLeft * right.TopLeft,
            left.TopRight * right.TopRight,
            left.BottomRight * right.BottomRight,
            left.BottomLeft * right.BottomLeft);

    /// <summary>
    /// Multiplies all four corners of <paramref name="left"/> by <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo operator *(ColorInfo left, Color4 right)
        => new(
            left.TopLeft * right,
            left.TopRight * right,
            left.BottomRight * right,
            left.BottomLeft * right);

    /// <summary>
    /// Multiplies all four corners of <paramref name="right"/> by <paramref name="left"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo operator *(Color4 left, ColorInfo right)
        => new(
            left * right.TopLeft,
            left * right.TopRight,
            left * right.BottomRight,
            left * right.BottomLeft);

    /// <summary>
    /// Scales all four corners of <paramref name="color"/> by <paramref name="scalar"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo operator *(ColorInfo color, float scalar)
        => new(
            color.TopLeft * scalar,
            color.TopRight * scalar,
            color.BottomRight * scalar,
            color.BottomLeft * scalar);

    /// <summary>
    /// Scales all four corners of <paramref name="color"/> by <paramref name="scalar"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ColorInfo operator *(float scalar, ColorInfo color) => color * scalar;

    /// <summary>
    /// Determines whether two <see cref="ColorInfo"/> values are equal.
    /// </summary>
    public static bool operator ==(ColorInfo left, ColorInfo right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="ColorInfo"/> values are not equal.
    /// </summary>
    public static bool operator !=(ColorInfo left, ColorInfo right) => !left.Equals(right);

    /// <summary>
    /// Bilinearly interpolates this color at <paramref name="normalizedPosition"/>, clamping coordinates to <c>[0, 1]</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Color4 Interpolate(Vector2 normalizedPosition)
    {
        if (HasSingleColor)
            return TopLeft;

        var u = Math.Clamp(normalizedPosition.X, 0f, 1f);
        var v = Math.Clamp(normalizedPosition.Y, 0f, 1f);

        var top = Color4.Lerp(TopLeft, TopRight, u);
        var bottom = Color4.Lerp(BottomLeft, BottomRight, u);
        return Color4.Lerp(top, bottom, v);
    }

    /// <summary>
    /// Returns a copy of this <see cref="ColorInfo"/> with every corner's alpha channel replaced by <paramref name="alpha"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ColorInfo WithAlpha(float alpha)
        => new(
            TopLeft.WithAlpha(alpha),
            TopRight.WithAlpha(alpha),
            BottomRight.WithAlpha(alpha),
            BottomLeft.WithAlpha(alpha));

    /// <summary>
    /// Returns a copy of this <see cref="ColorInfo"/> with every corner's alpha channel multiplied by <paramref name="factor"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ColorInfo MultiplyAlpha(float factor)
        => new(
            TopLeft.MultiplyAlpha(factor),
            TopRight.MultiplyAlpha(factor),
            BottomRight.MultiplyAlpha(factor),
            BottomLeft.MultiplyAlpha(factor));

    /// <inheritdoc />
    public bool Equals(ColorInfo other)
        => TopLeft.Equals(other.TopLeft)
            && TopRight.Equals(other.TopRight)
            && BottomRight.Equals(other.BottomRight)
            && BottomLeft.Equals(other.BottomLeft);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ColorInfo other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(TopLeft, TopRight, BottomRight, BottomLeft);

    /// <inheritdoc />
    public override string ToString()
        => HasSingleColor
            ? TopLeft.ToString()
            : string.Create(CultureInfo.InvariantCulture, $"(TL:{TopLeft}, TR:{TopRight}, BR:{BottomRight}, BL:{BottomLeft})");
}
