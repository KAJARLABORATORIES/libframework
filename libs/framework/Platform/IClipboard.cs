namespace kajarlabs.Framework.Platform;

/// <summary>
/// Provides access to the system or host-isolated plain-text clipboard.
/// </summary>
public interface IClipboard
{
    /// <summary>
    /// Gets the current plain-text content from the clipboard, or <see langword="null"/>
    /// when no text is available.
    /// </summary>
    string? GetText();

    /// <summary>
    /// Replaces the clipboard content with the specified plain <paramref name="text"/>.
    /// </summary>
    /// <param name="text">The text to place on the clipboard.</param>
    void SetText(string text);
}
