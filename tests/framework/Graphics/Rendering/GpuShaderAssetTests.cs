using System.Text;
using kajarlabs.Framework.Graphics.Rendering;

namespace kajarlabs.Framework.Tests.Graphics.Rendering;

public sealed class GpuShaderAssetTests
{
    [Fact]
    public void BuiltInSprite2DShadersExposeAllMultiBackendEmbeddedPayloads()
    {
        Assert.Equal(GpuShaderStage.Vertex, BuiltInShaders.SPRITE_2D_VERTEX.Stage);
        Assert.Equal(1u, BuiltInShaders.SPRITE_2D_VERTEX.NumUniformBuffers);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_VERTEX.NumSamplers);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_VERTEX.NumStorageTextures);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_VERTEX.NumStorageBuffers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.SPRITE_2D_FRAGMENT.Stage);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_FRAGMENT.NumUniformBuffers);
        Assert.Equal(1u, BuiltInShaders.SPRITE_2D_FRAGMENT.NumSamplers);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_FRAGMENT.NumStorageTextures);
        Assert.Equal(0u, BuiltInShaders.SPRITE_2D_FRAGMENT.NumStorageBuffers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.Stage);
        Assert.Equal(1u, BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.NumUniformBuffers);
        Assert.Equal(1u, BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.NumSamplers);
        Assert.Equal(0u, BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.NumStorageTextures);
        Assert.Equal(0u, BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.NumStorageBuffers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.SPRITE_2D_MASKED_FRAGMENT.Stage);
        Assert.Equal(1u, BuiltInShaders.SPRITE_2D_MASKED_FRAGMENT.NumUniformBuffers);
        Assert.Equal(1u, BuiltInShaders.SPRITE_2D_MASKED_FRAGMENT.NumSamplers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.MSDF_TEXT_2D_MASKED_FRAGMENT.Stage);
        Assert.Equal(2u, BuiltInShaders.MSDF_TEXT_2D_MASKED_FRAGMENT.NumUniformBuffers);
        Assert.Equal(1u, BuiltInShaders.MSDF_TEXT_2D_MASKED_FRAGMENT.NumSamplers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.ROUNDED_SHAPE_2D_FRAGMENT.Stage);
        Assert.Equal(2u, BuiltInShaders.ROUNDED_SHAPE_2D_FRAGMENT.NumUniformBuffers);
        Assert.Equal(0u, BuiltInShaders.ROUNDED_SHAPE_2D_FRAGMENT.NumSamplers);

        Assert.Equal(GpuShaderStage.Fragment, BuiltInShaders.EDGE_EFFECT_2D_FRAGMENT.Stage);
        Assert.Equal(2u, BuiltInShaders.EDGE_EFFECT_2D_FRAGMENT.NumUniformBuffers);
        Assert.Equal(0u, BuiltInShaders.EDGE_EFFECT_2D_FRAGMENT.NumSamplers);

        var allShaders = new[]
        {
            BuiltInShaders.SPRITE_2D_VERTEX,
            BuiltInShaders.SPRITE_2D_FRAGMENT,
            BuiltInShaders.MSDF_TEXT_2D_FRAGMENT,
            BuiltInShaders.SPRITE_2D_MASKED_FRAGMENT,
            BuiltInShaders.MSDF_TEXT_2D_MASKED_FRAGMENT,
            BuiltInShaders.ROUNDED_SHAPE_2D_FRAGMENT,
            BuiltInShaders.EDGE_EFFECT_2D_FRAGMENT,
        };

        foreach (var descriptor in allShaders)
        {
            var spirv = descriptor.SelectVariant(GpuShaderFormats.SpirV);
            Assert.Equal("main", spirv.Entrypoint);
            var spirvBytes = spirv.LoadBytecode();
            Assert.True(spirvBytes.Length > 16);
            // SPIR-V magic number: 0x07230203 (little-endian: 03 02 23 07)
            Assert.Equal(0x03, spirvBytes.Span[0]);
            Assert.Equal(0x02, spirvBytes.Span[1]);
            Assert.Equal(0x23, spirvBytes.Span[2]);
            Assert.Equal(0x07, spirvBytes.Span[3]);

            var dxil = descriptor.SelectVariant(GpuShaderFormats.Dxil);
            Assert.Equal("main", dxil.Entrypoint);
            var dxilBytes = dxil.LoadBytecode();
            Assert.True(dxilBytes.Length > 16);
            // DXIL container magic: "DXBC"
            Assert.Equal("DXBC", Encoding.ASCII.GetString(dxilBytes.Span[..4]));

            var msl = descriptor.SelectVariant(GpuShaderFormats.Msl);
            Assert.Equal("main0", msl.Entrypoint);
            var mslSource = Encoding.UTF8.GetString(msl.LoadBytecode().Span);
            Assert.Contains("metal_stdlib", mslSource, StringComparison.Ordinal);
            Assert.Contains("main0(", mslSource, StringComparison.Ordinal);
        }

        var msdfMsl = Encoding.UTF8.GetString(
            BuiltInShaders.MSDF_TEXT_2D_FRAGMENT.SelectVariant(GpuShaderFormats.Msl).LoadBytecode().Span);
        Assert.Contains("MsdfParams", msdfMsl, StringComparison.Ordinal);
        Assert.Contains("fwidth(", msdfMsl, StringComparison.Ordinal);

        var maskedMsl = Encoding.UTF8.GetString(
            BuiltInShaders.SPRITE_2D_MASKED_FRAGMENT.SelectVariant(GpuShaderFormats.Msl).LoadBytecode().Span);
        Assert.Contains("MaskStackParams", maskedMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn0)]]", maskedMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn1)]]", maskedMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn2)]]", maskedMsl, StringComparison.Ordinal);

        var roundedMsl = Encoding.UTF8.GetString(
            BuiltInShaders.ROUNDED_SHAPE_2D_FRAGMENT.SelectVariant(GpuShaderFormats.Msl).LoadBytecode().Span);
        Assert.Contains("RoundedShapeParams", roundedMsl, StringComparison.Ordinal);
        Assert.Contains("MaskStackParams", roundedMsl, StringComparison.Ordinal);
        // Contiguous stage-input prefix (locn0 + locn1) is required for D3D12 DXIL VS->PS linkage.
        Assert.Contains("[[user(locn0)]]", roundedMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn1)]]", roundedMsl, StringComparison.Ordinal);
        Assert.DoesNotContain("[[user(locn2)]]", roundedMsl, StringComparison.Ordinal);

        var edgeEffectMsl = Encoding.UTF8.GetString(
            BuiltInShaders.EDGE_EFFECT_2D_FRAGMENT.SelectVariant(GpuShaderFormats.Msl).LoadBytecode().Span);
        Assert.Contains("EdgeEffectParams", edgeEffectMsl, StringComparison.Ordinal);
        Assert.Contains("MaskStackParams", edgeEffectMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn0)]]", edgeEffectMsl, StringComparison.Ordinal);
        Assert.Contains("[[user(locn1)]]", edgeEffectMsl, StringComparison.Ordinal);
        Assert.DoesNotContain("[[user(locn2)]]", edgeEffectMsl, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectVariantMatchesSupportedFormatOrThrowsWhenIncompatible()
    {
        var vertex = BuiltInShaders.SPRITE_2D_VERTEX;

        Assert.Equal(GpuShaderFormats.SpirV, vertex.SelectVariant(GpuShaderFormats.SpirV | GpuShaderFormats.Dxil).Format);
        Assert.Equal(GpuShaderFormats.Dxil, vertex.SelectVariant(GpuShaderFormats.Dxil).Format);
        Assert.Equal(GpuShaderFormats.Msl, vertex.SelectVariant(GpuShaderFormats.Msl).Format);

        Assert.Throws<NotSupportedException>(() => vertex.SelectVariant(GpuShaderFormats.None));
        Assert.Throws<NotSupportedException>(() => vertex.SelectVariant(GpuShaderFormats.Private));
    }
}
