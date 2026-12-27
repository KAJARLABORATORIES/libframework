namespace kajarlabs.Framework.DevTools.Snapshots;

/// <summary>
/// Immutable record of a single MCP tool invocation observed by a DevTools MCP server.
/// </summary>
public sealed record McpToolCallRecord(
    long SequenceId,
    DateTimeOffset Timestamp,
    string ToolName,
    string? ArgumentsSummary,
    double DurationMs,
    bool IsError);

/// <summary>
/// Immutable snapshot of MCP server connectivity, active sessions, and recent tool invocations.
/// </summary>
public sealed record McpActivitySnapshot(
    bool IsRunning,
    string? EndpointUri,
    int ActiveSessionCount,
    string? LastClientName,
    long TotalCalls,
    long LatestSequenceId,
    int Capacity,
    IReadOnlyList<McpToolCallRecord> Calls);

/// <summary>
/// Read-only feed exposing live MCP server status and tool call history to UI overlays or diagnostics
/// without coupling consumers to the MCP transport SDK.
/// </summary>
public interface IDevToolsMcpActivityFeed
{
    /// <summary>
    /// Captures a snapshot of current MCP server status and recent tool calls.
    /// </summary>
    /// <param name="afterSequenceId">Optional exclusive lower bound on <see cref="McpToolCallRecord.SequenceId"/>.</param>
    /// <param name="maxCount">Maximum number of recent tool calls to return (keeps the most recent matches).</param>
    /// <returns>An immutable <see cref="McpActivitySnapshot"/>.</returns>
    McpActivitySnapshot GetSnapshot(long? afterSequenceId = null, int maxCount = 100);

    /// <summary>
    /// Clears retained tool invocation history while preserving server connectivity metrics.
    /// </summary>
    void ClearHistory();
}
