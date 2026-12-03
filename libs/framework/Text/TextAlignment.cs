namespace kajarlabs.Framework.Text;

/// <summary>
/// Specifies horizontal text alignment for lines laid out by <see cref="TextBuilder"/> and rendered by
/// <see cref="Scene.SpriteText"/>.
/// </summary>
public enum TextAlignment
{
    /// <summary>
    /// Aligns each line to the left edge.
    /// </summary>
    Left = 0,

    /// <summary>
    /// Centers each line horizontally.
    /// </summary>
    Centre = 1,

    /// <summary>
    /// Aligns each line to the right edge.
    /// </summary>
    Right = 2,
}
