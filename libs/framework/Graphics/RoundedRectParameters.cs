using System.Numerics;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Graphics;

/// <summary>
/// Describes an analytical rounded rectangle or rounded border rendered via <see cref="IRenderer"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RoundedRectParameters : IEquatable<RoundedRectParameters>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RoundedRectParameters"/> struct.
    /// </summary>
    /// <param name="matrixInverse">The inverse transform mapping screen-space positions into local shape coordinates.</param>
    /// <param name="size">The shape dimensions in local coordinates.</param>
    /// <param name="cornerRadius">The per-corner rounding radii in local coordinates.</param>
    /// <param name="borderThickness">The interior border thickness in local coordinates.</param>
    /// <param name="borderColor">The uniform border RGBA color used during combined fill-and-border rendering.</param>
    /// <param name="smoothness">The screen-space anti-aliasing feather width in pixels (<c>0</c> for hard edges).</param>
    public RoundedRectParameters(
        Matrix3x2 matrixInverse,
        Vector2 size,
        CornerRadius cornerRadius,
        float borderThickness = 0f,
        Color4 borderColor = default,
        float smoothness = 1f)
    {
        MatrixInverse = matrixInverse;
        Size = size;
        CornerRadius = cornerRadius;
        BorderThickness = borderThickness;
        BorderColor = borderColor;
        Smoothness = smoothness;
    }

    /// <summary>
    /// Gets the inverse transform mapping screen-space positions into local shape coordinates.
    /// </summary>
    public Matrix3x2 MatrixInverse { get; }

    /// <summary>
    /// Gets the local shape dimensions.
    /// </summary>
    public Vector2 Size { get; }

    /// <summary>
    /// Gets the per-corner rounding radii in local units.
    /// </summary>
    public CornerRadius CornerRadius { get; }

    /// <summary>
    /// Gets the interior border thickness in local units.
    /// </summary>
    public float BorderThickness { get; }

    /// <summary>
    /// Gets the uniform RGBA border color used when rendering a filled rounded rectangle with a solid border.
    /// </summary>
    public Color4 BorderColor { get; }

    /// <summary>
    /// Gets the screen-space anti-aliasing transition width in pixels (<c>0</c> disables feathering).
    /// </summary>
    public float Smoothness { get; }

    /// <summary>
    /// Determines whether two <see cref="RoundedRectParameters"/> values are equal.
    /// </summary>
    public static bool operator ==(RoundedRectParameters left, RoundedRectParameters right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="RoundedRectParameters"/> values are not equal.
    /// </summary>
    public static bool operator !=(RoundedRectParameters left, RoundedRectParameters right) => !left.Equals(right);

    internal void Validate(string paramName)
    {
        if (!float.IsFinite(Size.X) || !float.IsFinite(Size.Y) || Size.X < 0f || Size.Y < 0f)
            throw new ArgumentOutOfRangeException(paramName, Size, "Rounded rectangle size components must be finite and non-negative.");

        CornerRadius.ValidateNonNegativeFinite(paramName);

        if (!float.IsFinite(BorderThickness) || BorderThickness < 0f)
            throw new ArgumentOutOfRangeException(paramName, BorderThickness, "Border thickness must be finite and non-negative.");

        if (!float.IsFinite(Smoothness) || Smoothness < 0f)
            throw new ArgumentOutOfRangeException(paramName, Smoothness, "Smoothness must be finite and non-negative.");
    }

    internal GpuRoundedShapeUniform ToFragmentUniform(bool borderOnly)
    {
        var halfSize = Size * 0.5f;
        var clamped = CornerRadius.ClampTo(Size);
        var m = MatrixInverse;

        return new GpuRoundedShapeUniform(
            new Vector4(m.M11, m.M21, m.M31 - halfSize.X, halfSize.X),
            new Vector4(m.M12, m.M22, m.M32 - halfSize.Y, halfSize.Y),
            new Vector4(clamped.TopRight, clamped.BottomRight, clamped.TopLeft, clamped.BottomLeft),
            borderOnly ? Vector4.Zero : BorderColor.ToVector4(),
            BorderThickness,
            Smoothness,
            borderOnly ? 1f : 0f,
            0f);
    }

    /// <inheritdoc />
    public bool Equals(RoundedRectParameters other)
        => MatrixInverse.Equals(other.MatrixInverse)
            && Size.Equals(other.Size)
            && CornerRadius.Equals(other.CornerRadius)
            && normalizeZero(BorderThickness).Equals(normalizeZero(other.BorderThickness))
            && BorderColor.Equals(other.BorderColor)
            && normalizeZero(Smoothness).Equals(normalizeZero(other.Smoothness));

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is RoundedRectParameters other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(
            MatrixInverse,
            Size,
            CornerRadius,
            normalizeZero(BorderThickness),
            BorderColor,
            normalizeZero(Smoothness));

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
