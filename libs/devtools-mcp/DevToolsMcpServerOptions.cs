namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Configuration options for <see cref="DevToolsMcpServer"/>.
/// </summary>
public sealed class DevToolsMcpServerOptions
{
    /// <summary>
    /// Default MCP server name reported during the <c>initialize</c> handshake.
    /// </summary>
    public const string DEFAULT_SERVER_NAME = "kajarlabs.Framework.DevTools";

    /// <summary>
    /// Default MCP server version reported during the <c>initialize</c> handshake.
    /// </summary>
    public const string DEFAULT_SERVER_VERSION = "0.1.0";

    /// <summary>
    /// Default HTTP endpoint path for MCP Streamable HTTP requests.
    /// </summary>
    public const string DEFAULT_ENDPOINT_PATH = "/mcp";

    /// <summary>
    /// Gets the local TCP port on <c>127.0.0.1</c> to listen on, or <c>0</c> to bind an ephemeral port.
    /// </summary>
    public int Port { get; init; }

    /// <summary>
    /// Gets the HTTP path serving MCP Streamable HTTP requests (for example, <c>/mcp</c>).
    /// </summary>
    public string EndpointPath { get; init; } = DEFAULT_ENDPOINT_PATH;

    /// <summary>
    /// Gets the server name reported in MCP <c>serverInfo</c>.
    /// </summary>
    public string ServerName { get; init; } = DEFAULT_SERVER_NAME;

    /// <summary>
    /// Gets the server version reported in MCP <c>serverInfo</c>.
    /// </summary>
    public string ServerVersion { get; init; } = DEFAULT_SERVER_VERSION;

    /// <summary>
    /// Gets optional additional <see cref="IDevToolsMcpToolProvider"/> instances whose tools are exposed alongside the built-in DevTools tools.
    /// </summary>
    public IReadOnlyList<IDevToolsMcpToolProvider>? AdditionalToolProviders { get; init; }

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(Port);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Port, 65535);
        ArgumentException.ThrowIfNullOrWhiteSpace(EndpointPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(ServerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(ServerVersion);

        if (AdditionalToolProviders is { Count: > 0 } providers)
        {
            for (var i = 0; i < providers.Count; i++)
                ArgumentNullException.ThrowIfNull(providers[i], nameof(AdditionalToolProviders));
        }
    }

    internal string NormalizeEndpointPath()
    {
        var trimmed = EndpointPath.Trim();
        if (!trimmed.StartsWith('/'))
            trimmed = "/" + trimmed;

        return trimmed.Length > 1 ? trimmed.TrimEnd('/') : trimmed;
    }
}
