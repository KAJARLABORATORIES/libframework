using System.Text.Json.Serialization;
using kajarlabs.Framework.DevTools.Snapshots;

namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> for NativeAOT-compatible serialization
/// of all DevTools MCP snapshot and response payloads.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SceneGraphSnapshot))]
[JsonSerializable(typeof(DrawableNodeSnapshot))]
[JsonSerializable(typeof(DrawableDetailSnapshot))]
[JsonSerializable(typeof(DrawableMatchSnapshot))]
[JsonSerializable(typeof(IReadOnlyList<DrawableMatchSnapshot>))]
[JsonSerializable(typeof(FrameStatsSnapshot))]
[JsonSerializable(typeof(ThreadStatsSnapshot))]
[JsonSerializable(typeof(AudioStateSnapshot))]
[JsonSerializable(typeof(AudioBusSnapshot))]
[JsonSerializable(typeof(LogSnapshot))]
[JsonSerializable(typeof(LogEntrySnapshot))]
[JsonSerializable(typeof(InputDispatchResult))]
public sealed partial class DevToolsMcpJsonContext : JsonSerializerContext;

/// <summary>
/// Structured acknowledgement returned by the <c>send_input</c> MCP tool.
/// </summary>
public sealed record InputDispatchResult(string Action, bool Accepted);
