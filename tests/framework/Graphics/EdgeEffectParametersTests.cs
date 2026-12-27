using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Tests.Graphics;

public sealed class EdgeEffectParametersTests
{
    [Fact]
    public void StructIsUnmanagedAndDefaultIsDisabled()
    {
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<EdgeEffectParameters>());
        Assert.False(RuntimeHelpers.IsReferenceOrContainsReferences<GpuEdgeEffectUniform>());
        Assert.Equal(96, Marshal.SizeOf<GpuEdgeEffectUniform>());

        var none = EdgeEffectParameters.NONE;
        Assert.Equal(EdgeEffectType.None, none.Type);
        Assert.False(none.IsVisible);
        Assert.Equal(default, none);
    }

    [Fact]
    public void IsVisibleRequiresActiveTypePositiveRadiusAndNonZeroAlpha()
    {
        var validShadow = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.5f),
            Radius = 12f,
            Offset = new Vector2(0f, 4f),
        };
        Assert.True(validShadow.IsVisible);

        var validGlow = validShadow with { Type = EdgeEffectType.Glow, Color = Color4.CYAN };
        Assert.True(validGlow.IsVisible);

        Assert.False((validShadow with { Type = EdgeEffectType.None }).IsVisible);
        Assert.False((validShadow with { Radius = 0f }).IsVisible);
        Assert.False((validShadow with { Color = Color4.BLACK.WithAlpha(0f) }).IsVisible);
    }

    [Fact]
    public void EqualityNormalizesNegativeZeroAndDistinguishesFields()
    {
        var a = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.4f),
            Radius = 0f,
            Roundness = 0f,
            Offset = new Vector2(0f, 0f),
            Hollow = false,
        };
        var b = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.4f),
            Radius = -0f,
            Roundness = -0f,
            Offset = new Vector2(-0f, -0f),
            Hollow = false,
        };

        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.False(a != b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        var hollow = a with { Hollow = true };
        Assert.NotEqual(a, hollow);
        Assert.True(a != hollow);
    }

    [Fact]
    public void ValidateRejectsInvalidTypeNegativeOrNonFiniteValues()
    {
        var badType = new EdgeEffectParameters { Type = (EdgeEffectType)99 };
        var negRadius = new EdgeEffectParameters { Type = EdgeEffectType.Shadow, Radius = -1f };
        var nanRadius = new EdgeEffectParameters { Type = EdgeEffectType.Shadow, Radius = float.NaN };
        var negRoundness = new EdgeEffectParameters { Type = EdgeEffectType.Shadow, Roundness = -2f };
        var infOffset = new EdgeEffectParameters { Type = EdgeEffectType.Shadow, Offset = new Vector2(float.PositiveInfinity, 0f) };

        Assert.Throws<ArgumentOutOfRangeException>(() => badType.Validate("p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => negRadius.Validate("p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => nanRadius.Validate("p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => negRoundness.Validate("p"));
        Assert.Throws<ArgumentOutOfRangeException>(() => infOffset.Validate("p"));
    }

    [Fact]
    public void ToFragmentUniformInheritsContainerCornerRadiusWhenRoundnessIsZeroAndOverridesWhenPositive()
    {
        var containerRadii = new CornerRadius(24f, 12f, 6f, 0f);
        var size = new Vector2(100f, 50f);

        var inherited = new EdgeEffectParameters
        {
            Type = EdgeEffectType.Shadow,
            Color = Color4.BLACK.WithAlpha(0.5f),
            Radius = 16f,
            Roundness = 0f,
            Offset = new Vector2(2f, 6f),
            Hollow = true,
        };

        var inheritedUniform = inherited.ToFragmentUniform(Matrix3x2.Identity, size, containerRadii, 1.5f);
        Assert.Equal(new Vector4(12f, 6f, 24f, 0f), inheritedUniform.EffectRadii);
        Assert.Equal(new Vector4(12f, 6f, 24f, 0f), inheritedUniform.HollowRadii);
        Assert.Equal(new Vector4(2f, 6f, 16f, 1.5f), inheritedUniform.OffsetAndParams);
        Assert.Equal(new Vector4(1f, 0f, 0f, 0f), inheritedUniform.Flags);

        var overridden = inherited with { Type = EdgeEffectType.Glow, Roundness = 100f, Hollow = false };
        var overriddenUniform = overridden.ToFragmentUniform(Matrix3x2.Identity, size, containerRadii, 1f);
        // Uniform roundness 100 clamped proportionally to 100x50 -> 25 on all 4 corners, while hollow still keeps container radii.
        Assert.Equal(new Vector4(25f, 25f, 25f, 25f), overriddenUniform.EffectRadii);
        Assert.Equal(new Vector4(12f, 6f, 24f, 0f), overriddenUniform.HollowRadii);
        Assert.Equal(new Vector4(0f, 1f, 0f, 0f), overriddenUniform.Flags);
    }
}
