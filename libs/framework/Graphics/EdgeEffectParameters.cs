using System.Numerics;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Graphics;

/// <summary>
/// Describes an analytical SDF drop shadow or outer glow rendered around a <see cref="Scene.CompositeDrawable"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct EdgeEffectParameters : IEquatable<EdgeEffectParameters>
{
    /// <summary>
    /// A disabled edge effect (<see cref="EdgeEffectType.None"/>) with zero overhead.
    /// </summary>
    public static EdgeEffectParameters NONE => default;

    /// <summary>
    /// Gets the edge effect style (<see cref="EdgeEffectType.None"/>, <see cref="EdgeEffectType.Shadow"/>, or <see cref="EdgeEffectType.Glow"/>).
    /// </summary>
    public EdgeEffectType Type { get; init; }

    /// <summary>
    /// Gets the RGBA color of the shadow or glow (modulated by the container's inherited draw color and alpha).
    /// </summary>
    public Color4 Color { get; init; }

    /// <summary>
    /// Gets the soft falloff radius in local units. Values &lt;= <c>0</c> disable rendering.
    /// </summary>
    public float Radius { get; init; }

    /// <summary>
    /// Gets an optional uniform corner radius override in local units.
    /// When <c>0</c> (default), the effect inherits the container's <see cref="CornerRadius"/> (including per-corner asymmetric radii).
    /// </summary>
    public float Roundness { get; init; }

    /// <summary>
    /// Gets the local-space offset of the shadow or glow relative to the container bounds.
    /// </summary>
    public Vector2 Offset { get; init; }

    /// <summary>
    /// Gets a value indicating whether the container's unshifted interior silhouette is punched out.
    /// Enable for translucent panels so shadows or glows do not tint through the container interior.
    /// </summary>
    public bool Hollow { get; init; }

    /// <summary>
    /// Gets a value indicating whether this edge effect produces visible output.
    /// </summary>
    public bool IsVisible => Type != EdgeEffectType.None && Radius > 0f && Color.A > 0f;

    /// <summary>
    /// Determines whether two <see cref="EdgeEffectParameters"/> values are equal.
    /// </summary>
    public static bool operator ==(EdgeEffectParameters left, EdgeEffectParameters right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="EdgeEffectParameters"/> values are not equal.
    /// </summary>
    public static bool operator !=(EdgeEffectParameters left, EdgeEffectParameters right) => !left.Equals(right);

    internal void Validate(string paramName)
    {
        if (Type is not (EdgeEffectType.None or EdgeEffectType.Shadow or EdgeEffectType.Glow))
            throw new ArgumentOutOfRangeException(paramName, Type, "Edge effect type must be None, Shadow, or Glow.");

        if (!float.IsFinite(Radius) || Radius < 0f)
            throw new ArgumentOutOfRangeException(paramName, Radius, "Edge effect radius must be finite and non-negative.");

        if (!float.IsFinite(Roundness) || Roundness < 0f)
            throw new ArgumentOutOfRangeException(paramName, Roundness, "Edge effect roundness must be finite and non-negative.");

        if (!float.IsFinite(Offset.X) || !float.IsFinite(Offset.Y))
            throw new ArgumentOutOfRangeException(paramName, Offset, "Edge effect offset components must be finite.");
    }

    internal GpuEdgeEffectUniform ToFragmentUniform(
        Matrix3x2 matrixInverse,
        Vector2 size,
        CornerRadius containerCornerRadius,
        float smoothness)
    {
        var halfSize = size * 0.5f;
        var hollowRadii = containerCornerRadius.ClampTo(size);
        var effectRadii = Roundness > 0f
            ? new CornerRadius(Roundness).ClampTo(size)
            : hollowRadii;
        var m = matrixInverse;

        return new GpuEdgeEffectUniform(
            new Vector4(m.M11, m.M21, m.M31 - halfSize.X, halfSize.X),
            new Vector4(m.M12, m.M22, m.M32 - halfSize.Y, halfSize.Y),
            new Vector4(effectRadii.TopRight, effectRadii.BottomRight, effectRadii.TopLeft, effectRadii.BottomLeft),
            new Vector4(hollowRadii.TopRight, hollowRadii.BottomRight, hollowRadii.TopLeft, hollowRadii.BottomLeft),
            new Vector4(Offset.X, Offset.Y, Radius, smoothness),
            new Vector4(Hollow ? 1f : 0f, Type == EdgeEffectType.Glow ? 1f : 0f, 0f, 0f));
    }

    /// <inheritdoc />
    public bool Equals(EdgeEffectParameters other)
        => Type == other.Type
            && Color.Equals(other.Color)
            && normalizeZero(Radius).Equals(normalizeZero(other.Radius))
            && normalizeZero(Roundness).Equals(normalizeZero(other.Roundness))
            && normalizeZero(Offset.X).Equals(normalizeZero(other.Offset.X))
            && normalizeZero(Offset.Y).Equals(normalizeZero(other.Offset.Y))
            && Hollow == other.Hollow;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is EdgeEffectParameters other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(
            Type,
            Color,
            normalizeZero(Radius),
            normalizeZero(Roundness),
            normalizeZero(Offset.X),
            normalizeZero(Offset.Y),
            Hollow);

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
