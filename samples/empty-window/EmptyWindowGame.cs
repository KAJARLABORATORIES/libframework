using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.EmptyWindow;

internal sealed partial class EmptyWindowGame : Game
{
    protected override void Load()
    {
        if (Logger.IsEnabled(LogLevel.Information))
        {
            var logsPath = Storage.GetFullPath("logs");
            logWindowOpened(Logger, logsPath);
        }
    }

    protected override void Exiting()
    {
        logSampleClosing(Logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Empty window opened. Log directory: {LogsPath}")]
    private static partial void logWindowOpened(ILogger logger, string logsPath);

    [LoggerMessage(Level = LogLevel.Information, Message = "Closing empty window sample.")]
    private static partial void logSampleClosing(ILogger logger);
}
