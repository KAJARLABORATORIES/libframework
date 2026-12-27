using System.Numerics;
using System.Runtime.CompilerServices;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Tests.Numerics;

public sealed class ColorInfoTests
{
    [Fact]
    public void LayoutIsUnmanagedAndTightlyPackedAt64Bytes()
    {
        Assert.Equal(64, Unsafe.SizeOf<ColorInfo>());
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<ColorInfo>());
    }

    [Fact]
    public void FactoriesAndImplicitConversionPopulateExpectedCorners()
    {
        ColorInfo fromImplicit = Color4.CYAN;
        Assert.True(fromImplicit.HasSingleColor);
        Assert.Equal(Color4.CYAN, fromImplicit.TopLeft);
        Assert.Equal(Color4.CYAN, fromImplicit.TopRight);
        Assert.Equal(Color4.CYAN, fromImplicit.BottomRight);
        Assert.Equal(Color4.CYAN, fromImplicit.BottomLeft);
        Assert.Equal(Color4.CYAN, fromImplicit.AverageColor);

        var horizontal = ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE);
        Assert.False(horizontal.HasSingleColor);
        Assert.Equal(Color4.RED, horizontal.TopLeft);
        Assert.Equal(Color4.BLUE, horizontal.TopRight);
        Assert.Equal(Color4.BLUE, horizontal.BottomRight);
        Assert.Equal(Color4.RED, horizontal.BottomLeft);

        var vertical = ColorInfo.VerticalGradient(Color4.GREEN, Color4.YELLOW);
        Assert.False(vertical.HasSingleColor);
        Assert.Equal(Color4.GREEN, vertical.TopLeft);
        Assert.Equal(Color4.GREEN, vertical.TopRight);
        Assert.Equal(Color4.YELLOW, vertical.BottomRight);
        Assert.Equal(Color4.YELLOW, vertical.BottomLeft);

        // Degenerate gradients with identical endpoints report HasSingleColor == true.
        Assert.True(ColorInfo.HorizontalGradient(Color4.WHITE, Color4.WHITE).HasSingleColor);
        Assert.True(ColorInfo.VerticalGradient(Color4.BLACK, Color4.BLACK).HasSingleColor);
    }

    [Fact]
    public void InterpolatePerformsClampedBilinearInterpolationAcrossCorners()
    {
        var gradient = new ColorInfo(
            topLeft: new Color4(1f, 0f, 0f, 1f),
            topRight: new Color4(0f, 1f, 0f, 1f),
            bottomRight: new Color4(0f, 0f, 1f, 0.5f),
            bottomLeft: new Color4(1f, 1f, 0f, 0.5f));

        Assert.Equal(gradient.TopLeft, gradient.Interpolate(new Vector2(0f, 0f)));
        Assert.Equal(gradient.TopRight, gradient.Interpolate(new Vector2(1f, 0f)));
        Assert.Equal(gradient.BottomRight, gradient.Interpolate(new Vector2(1f, 1f)));
        Assert.Equal(gradient.BottomLeft, gradient.Interpolate(new Vector2(0f, 1f)));

        // Out-of-range coordinates clamp safely to [0, 1].
        Assert.Equal(gradient.TopLeft, gradient.Interpolate(new Vector2(-2f, -1f)));
        Assert.Equal(gradient.BottomRight, gradient.Interpolate(new Vector2(3f, 5f)));

        var center = gradient.Interpolate(new Vector2(0.5f, 0.5f));
        var avg = gradient.AverageColor;
        Assert.Equal(avg.R, center.R, precision: 5);
        Assert.Equal(avg.G, center.G, precision: 5);
        Assert.Equal(avg.B, center.B, precision: 5);
        Assert.Equal(avg.A, center.A, precision: 5);
    }

    [Fact]
    public void OperatorsAlphaHelpersAndLerpWorkPerCorner()
    {
        var a = ColorInfo.HorizontalGradient(new Color4(1f, 0.5f, 0f, 1f), new Color4(0f, 0.5f, 1f, 0.5f));
        var b = ColorInfo.VerticalGradient(new Color4(0.5f, 1f, 1f, 1f), new Color4(1f, 1f, 0.5f, 0.5f));

        var product = a * b;
        Assert.Equal(a.TopLeft * b.TopLeft, product.TopLeft);
        Assert.Equal(a.TopRight * b.TopRight, product.TopRight);
        Assert.Equal(a.BottomRight * b.BottomRight, product.BottomRight);
        Assert.Equal(a.BottomLeft * b.BottomLeft, product.BottomLeft);

        var tinted = a * new Color4(0.5f, 0.5f, 0.5f, 0.5f);
        Assert.Equal(new Color4(0.5f, 0.5f, 0.5f, 0.5f) * a, tinted);
        Assert.Equal(a * 0.5f, 0.5f * a);

        var halfAlpha = a.MultiplyAlpha(0.5f);
        Assert.Equal(0.5f, halfAlpha.TopLeft.A, precision: 5);
        Assert.Equal(0.25f, halfAlpha.TopRight.A, precision: 5);

        var fixedAlpha = a.WithAlpha(0.2f);
        Assert.Equal(0.2f, fixedAlpha.TopLeft.A, precision: 5);
        Assert.Equal(0.2f, fixedAlpha.BottomRight.A, precision: 5);

        var mid = ColorInfo.Lerp(in a, in b, 0.5f);
        Assert.Equal(Color4.Lerp(a.TopLeft, b.TopLeft, 0.5f), mid.TopLeft);
        Assert.Equal(Color4.Lerp(a.TopRight, b.TopRight, 0.5f), mid.TopRight);
        Assert.Equal(Color4.Lerp(a.BottomRight, b.BottomRight, 0.5f), mid.BottomRight);
        Assert.Equal(Color4.Lerp(a.BottomLeft, b.BottomLeft, 0.5f), mid.BottomLeft);
    }

    [Fact]
    public void EqualityNormalizesNegativeZeroAndProvidesReadableToString()
    {
        var negZero = ColorInfo.SingleColor(new Color4(-0f, -0f, -0f, 1f));
        var posZero = ColorInfo.SingleColor(new Color4(0f, 0f, 0f, 1f));

        Assert.Equal(posZero, negZero);
        Assert.True(posZero == negZero);
        Assert.False(posZero != negZero);
        Assert.Equal(posZero.GetHashCode(), negZero.GetHashCode());

        Assert.Equal(Color4.RED.ToString(), ColorInfo.SingleColor(Color4.RED).ToString());
        Assert.Contains("TL:", ColorInfo.HorizontalGradient(Color4.RED, Color4.BLUE).ToString(), StringComparison.Ordinal);
    }
}
