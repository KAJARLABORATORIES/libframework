using System.Text.Json;

namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Represents the result returned by a <see cref="DevToolsMcpTool"/> invocation.
/// </summary>
public sealed class DevToolsMcpToolResult
{
    private DevToolsMcpToolResult(string? text, byte[]? imageBytes, string? imageMimeType, bool isError)
    {
        Text = text;
        ImageBytes = imageBytes;
        ImageMimeType = imageMimeType;
        IsError = isError;
    }

    /// <summary>
    /// Gets optional text or JSON payload returned by the tool.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Gets optional binary image payload returned by the tool.
    /// </summary>
    public ReadOnlyMemory<byte>? ImageBytes { get; }

    /// <summary>
    /// Gets the MIME type for <see cref="ImageBytes"/> (for example, <c>image/png</c>).
    /// </summary>
    public string? ImageMimeType { get; }

    /// <summary>
    /// Gets a value indicating whether the tool call resulted in an error.
    /// </summary>
    public bool IsError { get; }

    /// <summary>
    /// Creates a successful text (or JSON string) tool result.
    /// </summary>
    public static DevToolsMcpToolResult FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new DevToolsMcpToolResult(text, null, null, isError: false);
    }

    /// <summary>
    /// Creates a successful binary image tool result (emitted as an MCP <c>image</c> content block).
    /// </summary>
    public static DevToolsMcpToolResult FromImage(byte[] imageBytes, string mimeType = "image/png", string? captionText = null)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(mimeType);
        return new DevToolsMcpToolResult(captionText, imageBytes, mimeType, isError: false);
    }

    /// <summary>
    /// Creates a structured tool error result (<c>isError: true</c>).
    /// </summary>
    public static DevToolsMcpToolResult Error(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new DevToolsMcpToolResult(message, null, null, isError: true);
    }
}

/// <summary>
/// Describes a single MCP tool exposed by <see cref="DevToolsMcpServer"/> without runtime reflection.
/// </summary>
public sealed class DevToolsMcpTool
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DevToolsMcpTool"/> class.
    /// </summary>
    /// <param name="name">Unique snake_case tool name.</param>
    /// <param name="description">Human- and agent-readable tool description.</param>
    /// <param name="inputSchemaJson">JSON Schema object describing the tool's input arguments.</param>
    /// <param name="handler">Asynchronous handler invoked when the tool is called.</param>
    /// <param name="readOnly">Whether the tool only reads state without side effects.</param>
    public DevToolsMcpTool(
        string name,
        string description,
        string inputSchemaJson,
        Func<JsonElement?, CancellationToken, Task<DevToolsMcpToolResult>> handler,
        bool readOnly = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputSchemaJson);
        ArgumentNullException.ThrowIfNull(handler);

        Name = name;
        Description = description;
        InputSchema = JsonElement.Parse(inputSchemaJson);
        Handler = handler;
        ReadOnly = readOnly;
    }

    /// <summary>
    /// Gets the unique MCP tool name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the tool description.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the parsed JSON Schema object for the tool's parameters.
    /// </summary>
    public JsonElement InputSchema { get; }

    /// <summary>
    /// Gets a value indicating whether the tool is read-only.
    /// </summary>
    public bool ReadOnly { get; }

    /// <summary>
    /// Gets the tool invocation delegate.
    /// </summary>
    public Func<JsonElement?, CancellationToken, Task<DevToolsMcpToolResult>> Handler { get; }
}

/// <summary>
/// Provides a set of <see cref="DevToolsMcpTool"/> definitions to register with a <see cref="DevToolsMcpServer"/>.
/// </summary>
public interface IDevToolsMcpToolProvider
{
    /// <summary>
    /// Returns the tools contributed by this provider.
    /// </summary>
    IReadOnlyList<DevToolsMcpTool> GetTools();
}
