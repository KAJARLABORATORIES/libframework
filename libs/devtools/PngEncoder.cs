using System.Buffers.Binary;
using System.IO.Compression;

namespace kajarlabs.Framework.DevTools;

/// <summary>
/// Minimal, zero-dependency, NativeAOT-compatible RGBA8 PNG encoder.
/// </summary>
public static class PngEncoder
{
    private static readonly byte[] png_signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] crc32_table = buildCrc32Table();

    /// <summary>
    /// Encodes tightly packed RGBA8 pixels (4 bytes per pixel, top-to-bottom) as a standard 8-bit RGBA PNG image.
    /// </summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="rgba8Pixels">Tightly packed RGBA8 pixel data.</param>
    /// <returns>A byte array containing the complete PNG file.</returns>
    public static byte[] EncodeRgba8(int width, int height, ReadOnlySpan<byte> rgba8Pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);

        var expectedLength = checked(width * height * 4);
        if (rgba8Pixels.Length != expectedLength)
        {
            throw new ArgumentException(
                $"Expected {expectedLength} bytes for a {width}x{height} RGBA8 image, got {rgba8Pixels.Length}.",
                nameof(rgba8Pixels));
        }

        var compressedData = compressScanlines(width, height, rgba8Pixels);

        using var output = new MemoryStream(png_signature.Length + 25 + compressedData.Length + 24);
        output.Write(png_signature);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[0..4], width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], height);
        ihdr[8] = 8; // Bit depth: 8 bits per channel
        ihdr[9] = 6; // Color type: Truecolor with alpha (RGBA)
        ihdr[10] = 0; // Compression method: Deflate
        ihdr[11] = 0; // Filter method: Adaptive
        ihdr[12] = 0; // Interlace method: None

        writeChunk(output, "IHDR"u8, ihdr);
        writeChunk(output, "IDAT"u8, compressedData);
        writeChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);

        return output.ToArray();
    }

    private static byte[] compressScanlines(int width, int height, ReadOnlySpan<byte> rgba8Pixels)
    {
        var stride = checked(width * 4);

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                // PNG filter type 0 (None) prefix byte per scanline.
                zlib.WriteByte(0);
                zlib.Write(rgba8Pixels.Slice(y * stride, stride));
            }
        }

        return compressed.ToArray();
    }

    private static void writeChunk(Stream output, ReadOnlySpan<byte> chunkType, ReadOnlySpan<byte> data)
    {
        Span<byte> header = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, data.Length);
        output.Write(header);
        output.Write(chunkType);

        if (!data.IsEmpty)
            output.Write(data);

        var crc = computeCrc32(chunkType, data);
        BinaryPrimitives.WriteUInt32BigEndian(header, crc);
        output.Write(header);
    }

    private static uint computeCrc32(ReadOnlySpan<byte> chunkType, ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFF_FFFFu;

        for (var i = 0; i < chunkType.Length; i++)
            crc = crc32_table[(crc ^ chunkType[i]) & 0xFF] ^ (crc >> 8);

        for (var i = 0; i < data.Length; i++)
            crc = crc32_table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);

        return crc ^ 0xFFFF_FFFFu;
    }

    private static uint[] buildCrc32Table()
    {
        var table = new uint[256];

        for (uint n = 0; n < 256; n++)
        {
            var c = n;

            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB8_8320u ^ (c >> 1) : c >> 1;

            table[n] = c;
        }

        return table;
    }
}
