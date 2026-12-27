using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using kajarlabs.Framework.Graphics.Rendering.Vertices;

namespace kajarlabs.Framework.Graphics.Rendering;

[Flags]
internal enum GpuShaderFormats : uint
{
    None = 0,
    Private = 1 << 0,
    SpirV = 1 << 1,
    Dxbc = 1 << 2,
    Dxil = 1 << 3,
    Msl = 1 << 4,
    MetalLib = 1 << 5,
}

internal enum GpuSwapchainComposition
{
    Sdr = 0,
    SdrLinear = 1,
    HdrExtendedLinear = 2,
    Hdr10St2084 = 3,
}

internal enum GpuPresentMode
{
    VSync = 0,
    Immediate = 1,
    Mailbox = 2,
}

[Flags]
internal enum GpuTextureUsage : uint
{
    None = 0,
    Sampler = 1 << 0,
    ColorTarget = 1 << 1,
    DepthStencilTarget = 1 << 2,
}

internal readonly record struct GpuTextureFormat(uint RawValue)
{
    public static readonly GpuTextureFormat INVALID = new(0);
}

internal enum GpuPixelFormatKind
{
    Unsupported = 0,
    Rgba8 = 1,
    Bgra8 = 2,
}

internal readonly record struct GpuTextureDescription(
    uint Width,
    uint Height,
    GpuTextureFormat Format,
    GpuTextureUsage Usage);

internal enum GpuDeviceLifecycleState
{
    Uninitialized = 0,
    Initialized = 1,
    ShuttingDown = 2,
    Disposed = 3,
}

internal readonly record struct GpuOffscreenFrame(
    int SlotIndex,
    nint CommandBuffer,
    nint ColorTargetTexture,
    int Width,
    int Height);

internal enum GpuShaderStage
{
    Vertex = 0,
    Fragment = 1,
}

internal enum GpuPrimitiveTopology
{
    TriangleList = 0,
    TriangleStrip = 1,
    LineList = 2,
    LineStrip = 3,
    PointList = 4,
}

internal enum GpuVertexInputRate
{
    Vertex = 0,
    Instance = 1,
}

internal enum GpuVertexElementFormat
{
    Float = 0,
    Float2 = 1,
    Float3 = 2,
    Float4 = 3,
}

internal readonly record struct GpuVertexBufferBinding(
    uint Slot,
    uint Pitch,
    GpuVertexInputRate InputRate = GpuVertexInputRate.Vertex,
    uint InstanceStepRate = 0);

internal readonly record struct GpuVertexAttributeDescription(
    uint Location,
    uint BufferSlot,
    GpuVertexElementFormat Format,
    uint Offset);

internal sealed class GpuVertexLayout : IEquatable<GpuVertexLayout>
{
    public static readonly GpuVertexLayout TEXTURED_VERTEX_2D = new(
        [new GpuVertexBufferBinding(0, (uint)Marshal.SizeOf<TexturedVertex2D>())],
        [
            new GpuVertexAttributeDescription(0, 0, GpuVertexElementFormat.Float2, 0),
            new GpuVertexAttributeDescription(1, 0, GpuVertexElementFormat.Float2, 8),
            new GpuVertexAttributeDescription(2, 0, GpuVertexElementFormat.Float4, 16),
        ]);

    private readonly GpuVertexBufferBinding[] bufferBindings;
    private readonly GpuVertexAttributeDescription[] attributes;
    private readonly int cachedHashCode;

    public GpuVertexLayout(
        ReadOnlySpan<GpuVertexBufferBinding> bufferBindings,
        ReadOnlySpan<GpuVertexAttributeDescription> attributes)
    {
        this.bufferBindings = bufferBindings.ToArray();
        this.attributes = attributes.ToArray();
        cachedHashCode = computeHashCode(this.bufferBindings, this.attributes);
    }

    public ReadOnlySpan<GpuVertexBufferBinding> BufferBindings => bufferBindings;

    public ReadOnlySpan<GpuVertexAttributeDescription> Attributes => attributes;

    public static bool operator ==(GpuVertexLayout? left, GpuVertexLayout? right) => Equals(left, right);

    public static bool operator !=(GpuVertexLayout? left, GpuVertexLayout? right) => !Equals(left, right);

    public bool Equals(GpuVertexLayout? other)
    {
        if (ReferenceEquals(this, other))
            return true;

        if (other is null || cachedHashCode != other.cachedHashCode)
            return false;

        return bufferBindings.AsSpan().SequenceEqual(other.bufferBindings)
            && attributes.AsSpan().SequenceEqual(other.attributes);
    }

    public override bool Equals(object? obj) => obj is GpuVertexLayout other && Equals(other);

    public override int GetHashCode() => cachedHashCode;

    private static int computeHashCode(
        ReadOnlySpan<GpuVertexBufferBinding> bindings,
        ReadOnlySpan<GpuVertexAttributeDescription> attrs)
    {
        var hash = new HashCode();
        hash.Add(bindings.Length);

        foreach (var binding in bindings)
            hash.Add(binding);

        hash.Add(attrs.Length);

        foreach (var attr in attrs)
            hash.Add(attr);

        return hash.ToHashCode();
    }
}

internal readonly record struct GpuShaderCreateDescription(
    GpuShaderStage Stage,
    GpuShaderFormats Format,
    string Entrypoint,
    ReadOnlyMemory<byte> Bytecode,
    uint NumSamplers,
    uint NumStorageTextures,
    uint NumStorageBuffers,
    uint NumUniformBuffers);

internal readonly record struct GpuGraphicsPipelineDescription(
    nint VertexShader,
    nint FragmentShader,
    GpuVertexLayout VertexLayout,
    BlendingParameters Blending,
    GpuPrimitiveTopology Topology,
    GpuTextureFormat ColorTargetFormat);

internal enum GpuTransferBufferUsage
{
    Upload = 0,
    Download = 1,
}

[Flags]
internal enum GpuBufferUsage : uint
{
    None = 0,
    Vertex = 1 << 0,
    Index = 1 << 1,
}

internal enum GpuIndexElementSize
{
    SixteenBit = 0,
    ThirtyTwoBit = 1,
}

internal readonly record struct GpuTextureUploadSource(
    nint TransferBuffer,
    uint Offset,
    uint PixelsPerRow,
    uint RowsPerLayer);

internal readonly record struct GpuTextureRegion(
    nint Texture,
    uint X,
    uint Y,
    uint Width,
    uint Height);

internal enum QuadShaderMode : byte
{
    Sprite2D = 0,
    MsdfText2D = 1,
    RoundedShape2D = 2,
    EdgeEffect2D = 3,
}

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuMsdfFragmentUniform(
    Vector2 UnitRange,
    float DistanceBias,
    float Reserved);

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuMaskEntry(
    Vector4 Row0,
    Vector4 Row1,
    Vector4 Radii,
    Vector4 Params);

[InlineArray(GpuMaskStackUniform.MAX_MASKS)]
internal struct GpuMaskEntryArray
{
    private GpuMaskEntry element0;
}

[StructLayout(LayoutKind.Sequential)]
internal struct GpuMaskStackUniform
{
    public const int MAX_MASKS = 8;

    public Vector4 MaskMeta;
    public GpuMaskEntryArray Masks;

    public static GpuMaskStackUniform Create(ReadOnlySpan<MaskingParameters> stack)
    {
        var uniform = default(GpuMaskStackUniform);
        var count = Math.Min(stack.Length, MAX_MASKS);
        var startIndex = stack.Length - count;

        uniform.MaskMeta = new Vector4(count, 0f, 0f, 0f);

        for (var i = 0; i < count; i++)
            uniform.Masks[i] = stack[startIndex + i].ToGpuEntry();

        return uniform;
    }
}

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuRoundedShapeUniform(
    Vector4 Row0,
    Vector4 Row1,
    Vector4 Radii,
    Vector4 BorderColor,
    float BorderThickness,
    float Smoothness,
    float Mode,
    float Reserved);

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuEdgeEffectUniform(
    Vector4 Row0,
    Vector4 Row1,
    Vector4 EffectRadii,
    Vector4 HollowRadii,
    Vector4 OffsetAndParams,
    Vector4 Flags);
