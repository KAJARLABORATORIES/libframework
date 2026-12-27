using System.Numerics;
using System.Runtime.CompilerServices;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Tests.Numerics;

public sealed class CornerRadiusTests
{
    [Fact]
    public void LayoutIsUnmanagedAnd16Bytes()
    {
        Assert.Equal(16, Unsafe.SizeOf<CornerRadius>());
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<CornerRadius>());
    }

    [Fact]
    public void ConstructorsImplicitFloatAndFactoriesPopulateExpectedCorners()
    {
        CornerRadius uniform = 12f;
        Assert.True(uniform.HasRounding);
        Assert.True(uniform.IsUniform);
        Assert.Equal(12f, uniform.MaxRadius);
        Assert.Equal(new CornerRadius(12f, 12f, 12f, 12f), uniform);

        Assert.False(CornerRadius.ZERO.HasRounding);
        Assert.True(CornerRadius.ZERO.IsUniform);

        var topOnly = CornerRadius.Top(8f);
        Assert.Equal(new CornerRadius(8f, 8f, 0f, 0f), topOnly);
        Assert.False(topOnly.IsUniform);
        Assert.True(topOnly.HasRounding);

        Assert.Equal(new CornerRadius(0f, 0f, 6f, 6f), CornerRadius.Bottom(6f));
        Assert.Equal(new CornerRadius(4f, 0f, 0f, 4f), CornerRadius.Left(4f));
        Assert.Equal(new CornerRadius(0f, 10f, 10f, 0f), CornerRadius.Right(10f));
        Assert.Equal(new CornerRadius(5f), CornerRadius.All(5f));
    }

    [Fact]
    public void ClampToAppliesCssProportionalScalingForPillsAndAsymmetricCorners()
    {
        // Pill with huge radius clamps cleanly to half the shortest dimension.
        var pill = new CornerRadius(float.MaxValue).ClampTo(new Vector2(120f, 32f));
        Assert.Equal(16f, pill.TopLeft, precision: 4);
        Assert.Equal(16f, pill.TopRight, precision: 4);
        Assert.Equal(16f, pill.BottomRight, precision: 4);
        Assert.Equal(16f, pill.BottomLeft, precision: 4);

        // Top-only rounded tab on 100x24 can use full 24px vertical radius without artificial half-height cap.
        var tab = CornerRadius.Top(30f).ClampTo(new Vector2(100f, 24f));
        Assert.Equal(24f, tab.TopLeft, precision: 4);
        Assert.Equal(24f, tab.TopRight, precision: 4);
        Assert.Equal(0f, tab.BottomRight);
        Assert.Equal(0f, tab.BottomLeft);

        // Overlapping horizontal radii scale proportionally: 40 + 40 = 80 on width 60 -> factor 0.75 -> 30 each.
        var overlapping = new CornerRadius(40f, 40f, 0f, 0f).ClampTo(new Vector2(60f, 100f));
        Assert.Equal(30f, overlapping.TopLeft, precision: 4);
        Assert.Equal(30f, overlapping.TopRight, precision: 4);
        Assert.Equal(0f, overlapping.BottomRight);
        Assert.Equal(0f, overlapping.BottomLeft);

        // Degenerate dimensions and negative radii clamp safely to zero.
        Assert.Equal(CornerRadius.ZERO, new CornerRadius(10f).ClampTo(new Vector2(0f, 50f)));
        Assert.Equal(CornerRadius.ZERO, new CornerRadius(-5f, -2f, 0f, float.NaN).ClampTo(new Vector2(100f, 100f)));
    }

    [Fact]
    public void EvaluateSignedDistanceAndContainsLocalMatchRoundedPerCornerGeometry()
    {
        var size = new Vector2(100f, 100f);
        var uniform = new CornerRadius(20f);

        // Center is deeply inside (sd = -50).
        Assert.Equal(-50f, uniform.EvaluateSignedDistance(new Vector2(50f, 50f), size), precision: 4);
        Assert.True(uniform.ContainsLocal(new Vector2(50f, 50f), size));

        // Midpoint of top edge lies on boundary (sd = 0).
        Assert.Equal(0f, uniform.EvaluateSignedDistance(new Vector2(50f, 0f), size), precision: 4);
        Assert.True(uniform.ContainsLocal(new Vector2(50f, 0f), size));

        // Exact (0, 0) corner is outside a 20px rounded top-left arc by (20*sqrt(2) - 20) ~= 8.284px.
        var cornerSd = uniform.EvaluateSignedDistance(new Vector2(0f, 0f), size);
        Assert.Equal((20f * MathF.Sqrt(2f)) - 20f, cornerSd, precision: 4);
        Assert.False(uniform.ContainsLocal(new Vector2(0f, 0f), size));

        // Asymmetric radii: only TopLeft is rounded (30px); TopRight, BottomRight, BottomLeft remain sharp 90° corners.
        var asymmetric = new CornerRadius(30f, 0f, 0f, 0f);
        Assert.False(asymmetric.ContainsLocal(new Vector2(2f, 2f), size));
        Assert.True(asymmetric.ContainsLocal(new Vector2(99f, 1f), size));
        Assert.True(asymmetric.ContainsLocal(new Vector2(99f, 99f), size));
        Assert.True(asymmetric.ContainsLocal(new Vector2(1f, 99f), size));
    }

    [Fact]
    public void EqualityNormalizesNegativeZeroAndFormatsCleanly()
    {
        var a = new CornerRadius(-0f, 4f, -0f, 8f);
        var b = new CornerRadius(0f, 4f, 0f, 8f);

        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.False(a != b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        Assert.Equal("8", new CornerRadius(8f).ToString());
        Assert.Contains("TL:", new CornerRadius(8f, 4f, 2f, 0f).ToString(), StringComparison.Ordinal);
    }
}
