using System.Globalization;
using System.Text;
using kajarlabs.Framework.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace kajarlabs.Framework.Samples.GoDino.Persistence;

/// <summary>
/// Persists and loads the local GO DINO! high score using the host <see cref="Storage"/>.
/// </summary>
internal sealed partial class HighScoreStore
{
    private const string file_name = "go-dino-highscore.txt";

    private readonly Storage storage;
    private readonly ILogger logger;

    public HighScoreStore(Storage storage, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        this.storage = storage;
        this.logger = logger ?? NullLogger.Instance;
    }

    public int HighScore { get; private set; }

    public void Load()
    {
        try
        {
            if (!storage.Exists(file_name))
            {
                HighScore = 0;
                return;
            }

            using var stream = storage.GetStream(file_name, FileAccess.Read, FileMode.Open);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var text = reader.ReadToEnd().Trim();

            HighScore = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? Math.Max(0, parsed)
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logLoadFailed(logger, ex);
            HighScore = 0;
        }
    }

    public bool TrySave(int score)
    {
        if (score <= HighScore)
            return false;

        HighScore = score;

        try
        {
            using var stream = storage.GetStream(file_name, FileAccess.Write, FileMode.Create);
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            writer.Write(score.ToString(CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logSaveFailed(logger, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to load GO DINO! high score from storage.")]
    private static partial void logLoadFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to persist GO DINO! high score to storage.")]
    private static partial void logSaveFailed(ILogger logger, Exception ex);
}
