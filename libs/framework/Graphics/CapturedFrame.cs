namespace kajarlabs.Framework.Graphics;

/// <summary>
/// Represents an immutable RGBA8 pixel snapshot captured from a rendered frame.
/// </summary>
public sealed class CapturedFrame
{
    private readonly byte[] rgba8Pixels;

    /// <summary>
    /// Initializes a new instance of the <see cref="CapturedFrame"/> class.
    /// </summary>
    /// <param name="width">The frame width in pixels.</param>
    /// <param name="height">The frame height in pixels.</param>
    /// <param name="rgba8Pixels">Tightly packed RGBA8 pixel data (4 bytes per pixel, top-to-bottom).</param>
    public CapturedFrame(int width, int height, byte[] rgba8Pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
        ArgumentNullException.ThrowIfNull(rgba8Pixels);

        var expectedLength = checked(width * height * 4);

        if (rgba8Pixels.Length != expectedLength)
        {
            throw new ArgumentException(
                $"Expected {expectedLength} bytes for a {width}x{height} RGBA8 frame, got {rgba8Pixels.Length}.",
                nameof(rgba8Pixels));
        }

        Width = width;
        Height = height;
        this.rgba8Pixels = rgba8Pixels;
    }

    /// <summary>
    /// Gets the frame width in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the frame height in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the tightly packed RGBA8 pixel buffer (4 bytes per pixel, top-to-bottom).
    /// </summary>
    public ReadOnlyMemory<byte> Rgba8Pixels => rgba8Pixels;
}
