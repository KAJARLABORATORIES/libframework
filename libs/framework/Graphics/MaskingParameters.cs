using System.Numerics;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Graphics;

/// <summary>
/// Describes an analytical signed-distance-field (SDF) mask pushed onto <see cref="IRenderer"/>
/// for rounded or rotated/sheared clipping.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MaskingParameters : IEquatable<MaskingParameters>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MaskingParameters"/> struct.
    /// </summary>
    /// <param name="matrixInverse">The inverse transform mapping screen-space positions into mask-local coordinates.</param>
    /// <param name="size">The mask dimensions in local coordinates.</param>
    /// <param name="cornerRadius">The per-corner rounding radii in local coordinates.</param>
    /// <param name="smoothness">The screen-space anti-aliasing feather width in pixels (<c>0</c> for hard clipping).</param>
    /// <param name="inset">Optional inward distance inset in local coordinates (used to eliminate outer border AA fringe).</param>
    public MaskingParameters(
        Matrix3x2 matrixInverse,
        Vector2 size,
        CornerRadius cornerRadius,
        float smoothness = 1f,
        float inset = 0f)
    {
        MatrixInverse = matrixInverse;
        Size = size;
        CornerRadius = cornerRadius;
        Smoothness = smoothness;
        Inset = inset;
    }

    /// <summary>
    /// Gets the inverse transform mapping screen-space positions into local mask coordinates.
    /// </summary>
    public Matrix3x2 MatrixInverse { get; }

    /// <summary>
    /// Gets the local mask dimensions.
    /// </summary>
    public Vector2 Size { get; }

    /// <summary>
    /// Gets the per-corner rounding radii in local units.
    /// </summary>
    public CornerRadius CornerRadius { get; }

    /// <summary>
    /// Gets the screen-space anti-aliasing transition width in pixels (<c>0</c> disables feathering).
    /// </summary>
    public float Smoothness { get; }

    /// <summary>
    /// Gets the inward SDF distance inset in local units.
    /// </summary>
    public float Inset { get; }

    /// <summary>
    /// Determines whether two <see cref="MaskingParameters"/> values are equal.
    /// </summary>
    public static bool operator ==(MaskingParameters left, MaskingParameters right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="MaskingParameters"/> values are not equal.
    /// </summary>
    public static bool operator !=(MaskingParameters left, MaskingParameters right) => !left.Equals(right);

    internal void Validate(string paramName)
    {
        if (!float.IsFinite(Size.X) || !float.IsFinite(Size.Y) || Size.X < 0f || Size.Y < 0f)
            throw new ArgumentOutOfRangeException(paramName, Size, "Mask size components must be finite and non-negative.");

        CornerRadius.ValidateNonNegativeFinite(paramName);

        if (!float.IsFinite(Smoothness) || Smoothness < 0f)
            throw new ArgumentOutOfRangeException(paramName, Smoothness, "Mask smoothness must be finite and non-negative.");

        if (!float.IsFinite(Inset) || Inset < 0f)
            throw new ArgumentOutOfRangeException(paramName, Inset, "Mask inset must be finite and non-negative.");
    }

    internal GpuMaskEntry ToGpuEntry()
    {
        var halfSize = Size * 0.5f;
        var clamped = CornerRadius.ClampTo(Size);
        var m = MatrixInverse;

        return new GpuMaskEntry(
            new Vector4(m.M11, m.M21, m.M31 - halfSize.X, halfSize.X),
            new Vector4(m.M12, m.M22, m.M32 - halfSize.Y, halfSize.Y),
            new Vector4(clamped.TopRight, clamped.BottomRight, clamped.TopLeft, clamped.BottomLeft),
            new Vector4(Smoothness, Inset, 0f, 0f));
    }

    /// <inheritdoc />
    public bool Equals(MaskingParameters other)
        => MatrixInverse.Equals(other.MatrixInverse)
            && Size.Equals(other.Size)
            && CornerRadius.Equals(other.CornerRadius)
            && normalizeZero(Smoothness).Equals(normalizeZero(other.Smoothness))
            && normalizeZero(Inset).Equals(normalizeZero(other.Inset));

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is MaskingParameters other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(
            MatrixInverse,
            Size,
            CornerRadius,
            normalizeZero(Smoothness),
            normalizeZero(Inset));

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
