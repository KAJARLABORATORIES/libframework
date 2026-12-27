namespace kajarlabs.Framework.Logging;

/// <summary>
/// A destination that writes <see cref="LogMessage"/> entries from the background logging thread.
/// </summary>
public interface ILogSink : IDisposable
{
    /// <summary>
    /// Writes a formatted log entry to this sink.
    /// </summary>
    /// <param name="message">The log entry to write.</param>
    void Write(in LogMessage message);

    /// <summary>
    /// Flushes any buffered log output.
    /// </summary>
    void Flush();
}
