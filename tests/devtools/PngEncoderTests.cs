using System.Buffers.Binary;
using System.IO.Compression;
using kajarlabs.Framework.DevTools;

namespace kajarlabs.Framework.DevTools.Tests;

public sealed class PngEncoderTests
{
    [Fact]
    public void EncodeRgba8_ProducesValidPngWithExactPixelRoundTrip()
    {
        const int width = 3;
        const int height = 2;
        var pixels = new byte[width * height * 4];

        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)((i * 37 + 11) & 0xFF);

        var png = PngEncoder.EncodeRgba8(width, height, pixels);

        // Verify 8-byte PNG signature.
        ReadOnlySpan<byte> expectedSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        Assert.True(png.AsSpan(0, 8).SequenceEqual(expectedSignature));

        // Verify IHDR chunk.
        var ihdrLength = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(8, 4));
        Assert.Equal(13, ihdrLength);
        Assert.True(png.AsSpan(12, 4).SequenceEqual("IHDR"u8));
        Assert.Equal(width, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
        Assert.Equal(height, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
        Assert.Equal(8, png[24]); // 8-bit depth
        Assert.Equal(6, png[25]); // RGBA color type

        // Verify IDAT chunk and decompress scanlines.
        var idatOffset = 8 + 4 + 4 + ihdrLength + 4;
        var idatLength = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(idatOffset, 4));
        Assert.True(png.AsSpan(idatOffset + 4, 4).SequenceEqual("IDAT"u8));

        var compressedData = png.AsSpan(idatOffset + 8, idatLength).ToArray();
        using var input = new MemoryStream(compressedData);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var decompressed = new MemoryStream();
        zlib.CopyTo(decompressed);

        var rawScanlines = decompressed.ToArray();
        var stride = width * 4;
        Assert.Equal(height * (1 + stride), rawScanlines.Length);

        for (var y = 0; y < height; y++)
        {
            var rowOffset = y * (1 + stride);
            Assert.Equal(0, rawScanlines[rowOffset]); // Filter type 0 (None)
            Assert.True(rawScanlines.AsSpan(rowOffset + 1, stride).SequenceEqual(pixels.AsSpan(y * stride, stride)));
        }

        // Verify IEND chunk at the end.
        var iendOffset = idatOffset + 4 + 4 + idatLength + 4;
        Assert.Equal(0, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(iendOffset, 4)));
        Assert.True(png.AsSpan(iendOffset + 4, 4).SequenceEqual("IEND"u8));
        Assert.Equal(png.Length, iendOffset + 12);
    }

    [Fact]
    public void EncodeRgba8_ValidatesDimensionsAndBufferLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PngEncoder.EncodeRgba8(0, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => PngEncoder.EncodeRgba8(1, 0, []));
        Assert.Throws<ArgumentException>(() => PngEncoder.EncodeRgba8(2, 2, new byte[4]));
    }
}
