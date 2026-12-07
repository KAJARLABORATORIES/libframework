namespace kajarlabs.Framework.Platform;

internal sealed class InMemoryClipboard : IClipboard
{
    private readonly Lock syncLock = new();
    private string? currentText;

    public string? GetText()
    {
        lock (syncLock)
            return currentText;
    }

    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        lock (syncLock)
            currentText = text;
    }
}
