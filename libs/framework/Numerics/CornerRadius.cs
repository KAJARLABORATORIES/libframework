using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Numerics;

/// <summary>
/// Represents per-corner rounding radii for a 2D rectangle in clockwise order
/// (<see cref="TopLeft"/>, <see cref="TopRight"/>, <see cref="BottomRight"/>, <see cref="BottomLeft"/>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CornerRadius : IEquatable<CornerRadius>
{
    /// <summary>
    /// Gets a <see cref="CornerRadius"/> with zero rounding on all four corners.
    /// </summary>
    public static readonly CornerRadius ZERO = new(0f);

    /// <summary>
    /// Initializes a new instance of the <see cref="CornerRadius"/> struct with uniform rounding on all four corners.
    /// </summary>
    /// <param name="all">The radius applied to every corner.</param>
    public CornerRadius(float all)
        : this(all, all, all, all)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CornerRadius"/> struct with explicit per-corner radii in clockwise order.
    /// </summary>
    /// <param name="topLeft">The top-left corner radius.</param>
    /// <param name="topRight">The top-right corner radius.</param>
    /// <param name="bottomRight">The bottom-right corner radius.</param>
    /// <param name="bottomLeft">The bottom-left corner radius.</param>
    public CornerRadius(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
    }

    /// <summary>
    /// Gets the radius of the top-left corner.
    /// </summary>
    public float TopLeft { get; init; }

    /// <summary>
    /// Gets the radius of the top-right corner.
    /// </summary>
    public float TopRight { get; init; }

    /// <summary>
    /// Gets the radius of the bottom-right corner.
    /// </summary>
    public float BottomRight { get; init; }

    /// <summary>
    /// Gets the radius of the bottom-left corner.
    /// </summary>
    public float BottomLeft { get; init; }

    /// <summary>
    /// Gets a value indicating whether any corner has a strictly positive radius.
    /// </summary>
    public bool HasRounding => TopLeft > 0f || TopRight > 0f || BottomRight > 0f || BottomLeft > 0f;

    /// <summary>
    /// Gets a value indicating whether all four corners share the same radius.
    /// </summary>
    public bool IsUniform
        => normalizeZero(TopLeft).Equals(normalizeZero(TopRight))
            && normalizeZero(TopLeft).Equals(normalizeZero(BottomRight))
            && normalizeZero(TopLeft).Equals(normalizeZero(BottomLeft));

    /// <summary>
    /// Gets the largest corner radius across all four corners.
    /// </summary>
    public float MaxRadius => MathF.Max(MathF.Max(TopLeft, TopRight), MathF.Max(BottomRight, BottomLeft));

    /// <summary>
    /// Implicitly converts a uniform <see cref="float"/> radius into a <see cref="CornerRadius"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator CornerRadius(float radius) => new(radius);

    /// <summary>
    /// Creates a <see cref="CornerRadius"/> with uniform rounding on all four corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CornerRadius All(float radius) => new(radius);

    /// <summary>
    /// Creates a <see cref="CornerRadius"/> rounding only the top corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CornerRadius Top(float radius) => new(radius, radius, 0f, 0f);

    /// <summary>
    /// Creates a <see cref="CornerRadius"/> rounding only the bottom corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CornerRadius Bottom(float radius) => new(0f, 0f, radius, radius);

    /// <summary>
    /// Creates a <see cref="CornerRadius"/> rounding only the left corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CornerRadius Left(float radius) => new(radius, 0f, 0f, radius);

    /// <summary>
    /// Creates a <see cref="CornerRadius"/> rounding only the right corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static CornerRadius Right(float radius) => new(0f, radius, radius, 0f);

    /// <summary>
    /// Determines whether two <see cref="CornerRadius"/> values are equal.
    /// </summary>
    public static bool operator ==(CornerRadius left, CornerRadius right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="CornerRadius"/> values are not equal.
    /// </summary>
    public static bool operator !=(CornerRadius left, CornerRadius right) => !left.Equals(right);

    /// <summary>
    /// Clamps negative components to zero and proportionally scales all four corner radii to fit within
    /// <paramref name="size"/> following CSS Backgrounds and Borders Level 3 rules so adjacent corner arcs never overlap.
    /// </summary>
    /// <param name="size">The target rectangle dimensions in local units.</param>
    /// <returns>The safely clamped <see cref="CornerRadius"/>.</returns>
    public CornerRadius ClampTo(Vector2 size)
    {
        if (size.X <= 0f || size.Y <= 0f)
            return ZERO;

        var tl = float.IsNaN(TopLeft) ? 0f : MathF.Max(0f, TopLeft);
        var tr = float.IsNaN(TopRight) ? 0f : MathF.Max(0f, TopRight);
        var br = float.IsNaN(BottomRight) ? 0f : MathF.Max(0f, BottomRight);
        var bl = float.IsNaN(BottomLeft) ? 0f : MathF.Max(0f, BottomLeft);

        if (tl == 0f && tr == 0f && br == 0f && bl == 0f)
            return ZERO;

        // Guard against +Infinity sums before proportional scaling (e.g. float.MaxValue pills).
        var maxSide = MathF.Max(size.X, size.Y);
        tl = MathF.Min(tl, maxSide);
        tr = MathF.Min(tr, maxSide);
        br = MathF.Min(br, maxSide);
        bl = MathF.Min(bl, maxSide);

        var factor = 1f;

        var topSum = tl + tr;
        if (topSum > 0f)
            factor = MathF.Min(factor, size.X / topSum);

        var bottomSum = bl + br;
        if (bottomSum > 0f)
            factor = MathF.Min(factor, size.X / bottomSum);

        var leftSum = tl + bl;
        if (leftSum > 0f)
            factor = MathF.Min(factor, size.Y / leftSum);

        var rightSum = tr + br;
        if (rightSum > 0f)
            factor = MathF.Min(factor, size.Y / rightSum);

        return new CornerRadius(tl * factor, tr * factor, br * factor, bl * factor);
    }

    /// <summary>
    /// Evaluates the signed distance from <paramref name="localPoint"/> to the boundary of a rectangle
    /// spanning <c>[0, size.X] × [0, size.Y]</c> with clamped per-corner radii.
    /// Negative values lie inside the rounded rectangle, zero lies on the boundary, and positive values lie outside.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float EvaluateSignedDistance(Vector2 localPoint, Vector2 size)
    {
        var halfSize = size * 0.5f;
        var p = localPoint - halfSize;
        var clamped = ClampTo(size);

        // Local space has +Y downward: p.Y < 0 is Top, p.Y >= 0 is Bottom.
        float radius;
        if (p.X >= 0f)
            radius = p.Y < 0f ? clamped.TopRight : clamped.BottomRight;
        else
            radius = p.Y < 0f ? clamped.TopLeft : clamped.BottomLeft;

        var q = Vector2.Abs(p) - halfSize + new Vector2(radius);
        var outside = Vector2.Max(q, Vector2.Zero).Length();
        var inside = MathF.Min(MathF.Max(q.X, q.Y), 0f);
        return outside + inside - radius;
    }

    /// <summary>
    /// Determines whether <paramref name="localPoint"/> lies on or inside the rounded rectangle
    /// spanning <c>[0, size.X] × [0, size.Y]</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ContainsLocal(Vector2 localPoint, Vector2 size)
        => size.X > 0f && size.Y > 0f && EvaluateSignedDistance(localPoint, size) <= 0f;

    /// <summary>
    /// Validates that every corner radius is finite and non-negative.
    /// </summary>
    internal void ValidateNonNegativeFinite(string paramName)
    {
        if (!float.IsFinite(TopLeft) || TopLeft < 0f
            || !float.IsFinite(TopRight) || TopRight < 0f
            || !float.IsFinite(BottomRight) || BottomRight < 0f
            || !float.IsFinite(BottomLeft) || BottomLeft < 0f)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                this,
                "All CornerRadius components must be finite and non-negative.");
        }
    }

    /// <inheritdoc />
    public bool Equals(CornerRadius other)
        => normalizeZero(TopLeft).Equals(normalizeZero(other.TopLeft))
            && normalizeZero(TopRight).Equals(normalizeZero(other.TopRight))
            && normalizeZero(BottomRight).Equals(normalizeZero(other.BottomRight))
            && normalizeZero(BottomLeft).Equals(normalizeZero(other.BottomLeft));

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is CornerRadius other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(
            normalizeZero(TopLeft),
            normalizeZero(TopRight),
            normalizeZero(BottomRight),
            normalizeZero(BottomLeft));

    /// <inheritdoc />
    public override string ToString()
        => IsUniform
            ? string.Create(CultureInfo.InvariantCulture, $"{TopLeft:G9}")
            : string.Create(CultureInfo.InvariantCulture, $"(TL:{TopLeft:G9}, TR:{TopRight:G9}, BR:{BottomRight:G9}, BL:{BottomLeft:G9})");

    private static float normalizeZero(float value) => value == 0f ? 0f : value;
}
