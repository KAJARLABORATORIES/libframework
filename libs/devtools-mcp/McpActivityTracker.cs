using kajarlabs.Framework.DevTools.Snapshots;

namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Thread-safe, pre-allocated circular buffer tracking live MCP client activity and tool invocations.
/// </summary>
internal sealed class McpActivityTracker
{
    public const int DEFAULT_CAPACITY = 256;
    private const int max_args_summary_length = 120;

    private readonly Lock trackerLock = new();
    private readonly McpToolCallRecord[] slots;

    private int head;
    private int count;
    private long nextSequenceId;
    private string? lastClientName;

    public McpActivityTracker(int capacity = DEFAULT_CAPACITY)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(capacity, 0);
        Capacity = capacity;
        slots = new McpToolCallRecord[capacity];
    }

    public int Capacity { get; }

    public void RecordClientName(string? clientName)
    {
        if (string.IsNullOrWhiteSpace(clientName))
            return;

        lock (trackerLock)
            lastClientName = clientName.Trim();
    }

    public void RecordToolCall(string toolName, string? rawArgumentsJson, double durationMs, bool isError)
    {
        var summary = truncateArguments(rawArgumentsJson);
        var timestamp = DateTimeOffset.UtcNow;

        lock (trackerLock)
        {
            var seq = ++nextSequenceId;
            var writeIndex = count < slots.Length ? (head + count) % slots.Length : head;

            slots[writeIndex] = new McpToolCallRecord(
                seq,
                timestamp,
                toolName,
                summary,
                Math.Max(0.0, durationMs),
                isError);

            if (count < slots.Length)
                count++;
            else
                head = (head + 1) % slots.Length;
        }
    }

    public McpActivitySnapshot GetSnapshot(
        bool isRunning,
        string? endpointUri,
        int activeSessionCount,
        long? afterSequenceId = null,
        int maxCount = 100)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxCount, 0);

        var afterSeq = afterSequenceId ?? 0;

        lock (trackerLock)
        {
            var latestSeq = nextSequenceId;
            var client = lastClientName;

            if (count == 0)
            {
                return new McpActivitySnapshot(
                    isRunning,
                    endpointUri,
                    activeSessionCount,
                    client,
                    latestSeq,
                    latestSeq,
                    Capacity,
                    []);
            }

            var results = new List<McpToolCallRecord>(Math.Min(count, maxCount));

            for (var offset = count - 1; offset >= 0 && results.Count < maxCount; offset--)
            {
                var idx = (head + offset) % slots.Length;
                var record = slots[idx];

                if (record.SequenceId <= afterSeq)
                    break;

                results.Add(record);
            }

            results.Reverse();

            return new McpActivitySnapshot(
                isRunning,
                endpointUri,
                activeSessionCount,
                client,
                latestSeq,
                latestSeq,
                Capacity,
                results);
        }
    }

    public void ClearHistory()
    {
        lock (trackerLock)
        {
            Array.Clear(slots);
            head = 0;
            count = 0;
        }
    }

    private static string? truncateArguments(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = raw.Trim();
        return trimmed.Length <= max_args_summary_length
            ? trimmed
            : string.Concat(trimmed.AsSpan(0, max_args_summary_length - 1), "…");
    }
}
