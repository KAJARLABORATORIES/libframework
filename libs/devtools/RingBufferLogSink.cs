using kajarlabs.Framework.Logging;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools;

/// <summary>
/// Immutable snapshot of a single log entry retained in a <see cref="RingBufferLogSink"/>.
/// </summary>
public sealed record LogEntrySnapshot(
    long SequenceId,
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Category,
    int EventId,
    string Message,
    string? ExceptionType,
    string? ExceptionMessage);

/// <summary>
/// Immutable snapshot of log entries queried from a <see cref="RingBufferLogSink"/>.
/// </summary>
public sealed record LogSnapshot(
    long TotalWritten,
    long LatestSequenceId,
    int Capacity,
    IReadOnlyList<LogEntrySnapshot> Entries);

/// <summary>
/// A thread-safe, pre-allocated circular buffer implementing <see cref="ILogSink"/> for runtime diagnostics.
/// </summary>
public sealed class RingBufferLogSink : ILogSink
{
    /// <summary>
    /// The default number of log entries retained in the ring buffer.
    /// </summary>
    public const int DEFAULT_CAPACITY = 1024;

    private readonly Lock bufferLock = new();
    private readonly LogSlot[] slots;

    private int head;
    private int count;
    private long nextSequenceId;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="RingBufferLogSink"/> class.
    /// </summary>
    /// <param name="capacity">The maximum number of entries retained before overwriting the oldest entry.</param>
    public RingBufferLogSink(int capacity = DEFAULT_CAPACITY)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(capacity, 0);

        Capacity = capacity;
        slots = new LogSlot[capacity];
    }

    /// <summary>
    /// Gets the maximum number of entries retained by this sink.
    /// </summary>
    public int Capacity { get; }

    /// <summary>
    /// Gets the total number of log messages written to this sink since creation or the last <see cref="Clear"/>.
    /// </summary>
    public long TotalWritten => Volatile.Read(ref nextSequenceId);

    /// <inheritdoc />
    public void Write(in LogMessage message)
    {
        lock (bufferLock)
        {
            if (disposed)
                return;

            var sequenceId = ++nextSequenceId;
            var writeIndex = count < slots.Length ? (head + count) % slots.Length : head;

            slots[writeIndex] = new LogSlot(
                sequenceId,
                message.Timestamp,
                message.Level,
                message.Category,
                message.EventId.Id,
                message.Message,
                message.Exception?.GetType().FullName,
                message.Exception?.Message);

            if (count < slots.Length)
                count++;
            else
                head = (head + 1) % slots.Length;
        }
    }

    /// <summary>
    /// Queries retained log entries matching the optional filters, ordered oldest to newest.
    /// </summary>
    /// <param name="minLevel">Optional minimum <see cref="LogLevel"/> filter.</param>
    /// <param name="categoryContains">Optional case-insensitive substring matched against entry categories.</param>
    /// <param name="afterSequenceId">Optional exclusive lower bound on <see cref="LogEntrySnapshot.SequenceId"/>.</param>
    /// <param name="maxCount">Maximum number of matching entries to return (keeps the most recent matches).</param>
    /// <returns>An immutable <see cref="LogSnapshot"/>.</returns>
    public LogSnapshot GetSnapshot(
        LogLevel? minLevel = null,
        string? categoryContains = null,
        long? afterSequenceId = null,
        int maxCount = 200)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxCount, 0);

        var hasCategoryFilter = !string.IsNullOrEmpty(categoryContains);
        var minLevelValue = minLevel ?? LogLevel.Trace;
        var afterSeq = afterSequenceId ?? 0;

        lock (bufferLock)
        {
            var latestSeq = nextSequenceId;
            if (count == 0)
                return new LogSnapshot(latestSeq, latestSeq, Capacity, []);

            // Walk newest-to-oldest up to maxCount, then reverse to preserve chronological order.
            var results = new List<LogEntrySnapshot>(Math.Min(count, maxCount));

            for (var offset = count - 1; offset >= 0 && results.Count < maxCount; offset--)
            {
                var idx = (head + offset) % slots.Length;
                ref readonly var slot = ref slots[idx];

                if (slot.SequenceId <= afterSeq)
                    break;

                if (slot.Level < minLevelValue)
                    continue;

                if (hasCategoryFilter
                    && !slot.Category.Contains(categoryContains!, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(new LogEntrySnapshot(
                    slot.SequenceId,
                    slot.Timestamp,
                    slot.Level,
                    slot.Category,
                    slot.EventId,
                    slot.Message,
                    slot.ExceptionType,
                    slot.ExceptionMessage));
            }

            results.Reverse();
            return new LogSnapshot(latestSeq, latestSeq, Capacity, results);
        }
    }

    /// <summary>
    /// Clears all retained entries from the ring buffer.
    /// </summary>
    public void Clear()
    {
        lock (bufferLock)
        {
            Array.Clear(slots);
            head = 0;
            count = 0;
        }
    }

    /// <inheritdoc />
    public void Flush()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (bufferLock)
            disposed = true;
    }

    private readonly record struct LogSlot(
        long SequenceId,
        DateTimeOffset Timestamp,
        LogLevel Level,
        string Category,
        int EventId,
        string Message,
        string? ExceptionType,
        string? ExceptionMessage);
}
