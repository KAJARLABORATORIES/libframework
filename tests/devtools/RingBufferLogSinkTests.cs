using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.Logging;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools.Tests;

public sealed class RingBufferLogSinkTests
{
    [Fact]
    public void Write_OverwritesOldestEntriesWhenCapacityExceeded()
    {
        using var sink = new RingBufferLogSink(capacity: 3);

        for (var i = 1; i <= 5; i++)
        {
            var msg = new LogMessage(
                DateTimeOffset.UtcNow,
                LogLevel.Information,
                "Test.Category",
                new EventId(i),
                $"Message {i}",
                null);
            sink.Write(in msg);
        }

        var snapshot = sink.GetSnapshot();
        Assert.Equal(5, snapshot.TotalWritten);
        Assert.Equal(5, snapshot.LatestSequenceId);
        Assert.Equal(3, snapshot.Capacity);
        Assert.Equal(3, snapshot.Entries.Count);
        Assert.Equal([3L, 4L, 5L], [snapshot.Entries[0].SequenceId, snapshot.Entries[1].SequenceId, snapshot.Entries[2].SequenceId]);
        Assert.Equal("Message 3", snapshot.Entries[0].Message);
        Assert.Equal("Message 5", snapshot.Entries[2].Message);
    }

    [Fact]
    public void GetSnapshot_FiltersByLevelCategoryAfterSequenceAndMaxCount()
    {
        using var sink = new RingBufferLogSink(capacity: 16);

        write(sink, LogLevel.Debug, "Audio.Mixer", "debug audio");
        write(sink, LogLevel.Information, "Scene.Graph", "info scene");
        write(sink, LogLevel.Warning, "Audio.Mixer", "warn audio 1");
        write(sink, LogLevel.Error, "Audio.Mixer", "error audio 2", new InvalidOperationException("boom"));
        write(sink, LogLevel.Warning, "Platform.Host", "warn host");

        var audioWarnings = sink.GetSnapshot(minLevel: LogLevel.Warning, categoryContains: "audio");
        Assert.Equal(2, audioWarnings.Entries.Count);
        Assert.Equal("warn audio 1", audioWarnings.Entries[0].Message);
        Assert.Equal("error audio 2", audioWarnings.Entries[1].Message);
        Assert.Equal(typeof(InvalidOperationException).FullName, audioWarnings.Entries[1].ExceptionType);
        Assert.Equal("boom", audioWarnings.Entries[1].ExceptionMessage);

        var incremental = sink.GetSnapshot(afterSequenceId: 3);
        Assert.Equal(2, incremental.Entries.Count);
        Assert.Equal(4, incremental.Entries[0].SequenceId);
        Assert.Equal(5, incremental.Entries[1].SequenceId);

        var capped = sink.GetSnapshot(maxCount: 2);
        Assert.Equal(2, capped.Entries.Count);
        Assert.Equal(4, capped.Entries[0].SequenceId);
        Assert.Equal(5, capped.Entries[1].SequenceId);
    }

    [Fact]
    public void Clear_EmptiesRetainedEntries()
    {
        using var sink = new RingBufferLogSink(capacity: 4);
        write(sink, LogLevel.Information, "Cat", "hello");
        sink.Clear();

        var snapshot = sink.GetSnapshot();
        Assert.Empty(snapshot.Entries);
    }

    [Fact]
    public void Constructor_ThrowsOnNonPositiveCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RingBufferLogSink(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RingBufferLogSink(-1));
    }

    private static void write(
        RingBufferLogSink sink,
        LogLevel level,
        string category,
        string message,
        Exception? exception = null)
    {
        var log = new LogMessage(DateTimeOffset.UtcNow, level, category, default, message, exception);
        sink.Write(in log);
    }
}
