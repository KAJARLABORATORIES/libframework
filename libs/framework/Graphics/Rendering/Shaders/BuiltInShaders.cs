namespace kajarlabs.Framework.Graphics.Rendering;

/// <summary>
/// Built-in precompiled shader descriptors embedded as assembly resources.
/// </summary>
internal static class BuiltInShaders
{
    private const string resource_prefix = "kajarlabs.Framework.Resources.Shaders.Compiled.";

    public static readonly GpuShaderDescriptor SPRITE_2D_VERTEX = createSprite2DVertex();

    public static readonly GpuShaderDescriptor SPRITE_2D_FRAGMENT = createSprite2DFragment();

    public static readonly GpuShaderDescriptor MSDF_TEXT_2D_FRAGMENT = createMsdfText2DFragment();

    public static readonly GpuShaderDescriptor SPRITE_2D_MASKED_FRAGMENT = createSprite2DMaskedFragment();

    public static readonly GpuShaderDescriptor MSDF_TEXT_2D_MASKED_FRAGMENT = createMsdfText2DMaskedFragment();

    public static readonly GpuShaderDescriptor ROUNDED_SHAPE_2D_FRAGMENT = createRoundedShape2DFragment();

    public static readonly GpuShaderDescriptor EDGE_EFFECT_2D_FRAGMENT = createEdgeEffect2DFragment();

    private static GpuShaderDescriptor createSprite2DVertex()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "Sprite2D.vert",
            stage: GpuShaderStage.Vertex,
            numSamplers: 0,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 1,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "Sprite2D.vert.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "Sprite2D.vert.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "Sprite2D.vert.msl"),
            ]);
    }

    private static GpuShaderDescriptor createSprite2DFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "Sprite2D.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 1,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 0,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "Sprite2D.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "Sprite2D.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "Sprite2D.frag.msl"),
            ]);
    }

    private static GpuShaderDescriptor createMsdfText2DFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "MsdfText2D.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 1,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 1,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "MsdfText2D.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "MsdfText2D.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "MsdfText2D.frag.msl"),
            ]);
    }

    private static GpuShaderDescriptor createSprite2DMaskedFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "Sprite2DMasked.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 1,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 1,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "Sprite2DMasked.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "Sprite2DMasked.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "Sprite2DMasked.frag.msl"),
            ]);
    }

    private static GpuShaderDescriptor createMsdfText2DMaskedFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "MsdfText2DMasked.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 1,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 2,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "MsdfText2DMasked.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "MsdfText2DMasked.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "MsdfText2DMasked.frag.msl"),
            ]);
    }

    private static GpuShaderDescriptor createRoundedShape2DFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "RoundedShape2D.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 0,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 2,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "RoundedShape2D.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "RoundedShape2D.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "RoundedShape2D.frag.msl"),
            ]);
    }

    private static GpuShaderDescriptor createEdgeEffect2DFragment()
    {
        var assembly = typeof(BuiltInShaders).Assembly;

        return new GpuShaderDescriptor(
            name: "EdgeEffect2D.frag",
            stage: GpuShaderStage.Fragment,
            numSamplers: 0,
            numStorageTextures: 0,
            numStorageBuffers: 0,
            numUniformBuffers: 2,
            variants:
            [
                new GpuShaderVariant(GpuShaderFormats.SpirV, "main", assembly, resource_prefix + "EdgeEffect2D.frag.spv"),
                new GpuShaderVariant(GpuShaderFormats.Dxil, "main", assembly, resource_prefix + "EdgeEffect2D.frag.dxil"),
                new GpuShaderVariant(GpuShaderFormats.Msl, "main0", assembly, resource_prefix + "EdgeEffect2D.frag.msl"),
            ]);
    }
}
