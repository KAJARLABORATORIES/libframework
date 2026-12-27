using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using kajarlabs.Framework.DevTools.Snapshots;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Local, NativeAOT-compatible MCP Streamable HTTP server exposing a <see cref="DevToolsSession"/>
/// (and any optional <see cref="IDevToolsMcpToolProvider"/> extensions) strictly on <c>127.0.0.1</c>.
/// </summary>
public sealed partial class DevToolsMcpServer : IDevToolsMcpActivityFeed, IAsyncDisposable, IDisposable
{
    private const string session_id_header = "Mcp-Session-Id";

    private static readonly JsonTypeInfo<JsonRpcMessage> json_rpc_message_type_info =
        (JsonTypeInfo<JsonRpcMessage>)McpJsonUtilities.DefaultOptions.GetTypeInfo<JsonRpcMessage>();

    private readonly DevToolsMcpServerOptions options;
    private readonly ILoggerFactory? loggerFactory;
    private readonly ILogger? logger;
    private readonly string normalizedEndpointPath;
    private readonly List<Tool> protocolTools;
    private readonly Dictionary<string, DevToolsMcpTool> toolMap;
    private readonly ConcurrentDictionary<string, ActiveSession> sessions = new(StringComparer.Ordinal);
    private readonly McpActivityTracker activityTracker = new();
    private readonly Lock lifecycleLock = new();

    private HttpListener? listener;
    private CancellationTokenSource? serverCts;
    private Task? acceptLoopTask;
    private int resolvedPort;
    private int disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DevToolsMcpServer"/> class.
    /// </summary>
    /// <param name="session">The <see cref="DevToolsSession"/> exposed by this server.</param>
    /// <param name="options">Optional server configuration (defaults to ephemeral port on <c>127.0.0.1/mcp</c>).</param>
    /// <param name="loggerFactory">Optional logger factory for server diagnostics.</param>
    public DevToolsMcpServer(
        DevToolsSession session,
        DevToolsMcpServerOptions? options = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        this.options = options ?? new DevToolsMcpServerOptions();
        this.options.Validate();
        this.loggerFactory = loggerFactory;
        logger = loggerFactory?.CreateLogger<DevToolsMcpServer>();

        normalizedEndpointPath = this.options.NormalizeEndpointPath();
        (protocolTools, toolMap) = buildToolRegistry(session, this.options.AdditionalToolProviders);
    }

    /// <summary>
    /// Gets the resolved local HTTP endpoint URI once the server is started, or <see langword="null"/> before <see cref="Start"/>.
    /// </summary>
    public Uri? EndpointUri => IsRunning
        ? new Uri($"http://127.0.0.1:{Volatile.Read(ref resolvedPort)}{normalizedEndpointPath}")
        : null;

    /// <summary>
    /// Gets a value indicating whether the HTTP listener is currently accepting MCP requests.
    /// </summary>
    public bool IsRunning => Volatile.Read(ref listener) is { IsListening: true };

    /// <summary>
    /// Gets the live <see cref="IDevToolsMcpActivityFeed"/> reporting server connectivity and tool invocation history.
    /// </summary>
    public IDevToolsMcpActivityFeed ActivityFeed => this;

    /// <inheritdoc />
    public McpActivitySnapshot GetSnapshot(long? afterSequenceId = null, int maxCount = 100)
        => activityTracker.GetSnapshot(
            IsRunning,
            EndpointUri?.ToString(),
            sessions.Count,
            afterSequenceId,
            maxCount);

    /// <inheritdoc />
    public void ClearHistory() => activityTracker.ClearHistory();

    /// <summary>
    /// Starts listening for MCP Streamable HTTP requests on <c>127.0.0.1</c>.
    /// </summary>
    public void Start()
    {
        lock (lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

            if (listener is { IsListening: true })
                throw new InvalidOperationException("DevToolsMcpServer is already running.");

            var port = options.Port == 0 ? reserveEphemeralLoopbackPort() : options.Port;
            var createdListener = new HttpListener();
            createdListener.Prefixes.Add($"http://127.0.0.1:{port}/");
            createdListener.Start();

            var cts = new CancellationTokenSource();
            var token = cts.Token;
            Volatile.Write(ref resolvedPort, port);
            Volatile.Write(ref listener, createdListener);
            serverCts = cts;
            acceptLoopTask = Task.Run(() => runAcceptLoopAsync(createdListener, token));

            if (logger is not null)
                logServerStarted(logger, port, normalizedEndpointPath);
        }
    }

    /// <summary>
    /// Stops the HTTP listener and cleanly disposes all active MCP sessions.
    /// </summary>
    public async Task StopAsync()
    {
        HttpListener? activeListener;
        CancellationTokenSource? cts;
        Task? loopTask;

        lock (lifecycleLock)
        {
            activeListener = Interlocked.Exchange(ref listener, null);
            cts = serverCts;
            serverCts = null;
            loopTask = acceptLoopTask;
            acceptLoopTask = null;
        }

        if (cts is not null)
            await cts.CancelAsync().ConfigureAwait(false);

        if (activeListener is not null)
        {
            try
            {
                activeListener.Stop();
            }
            catch (ObjectDisposedException)
            {
            }

            activeListener.Close();
        }

        if (loopTask is not null)
        {
            try
            {
                await loopTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        cts?.Dispose();

        foreach (var kvp in sessions)
        {
            if (sessions.TryRemove(kvp.Key, out var activeSession))
                await activeSession.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        await StopAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private async Task runAcceptLoopAsync(HttpListener activeListener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && activeListener.IsListening)
        {
            HttpListenerContext context;

            try
            {
                context = await activeListener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested || !activeListener.IsListening)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            _ = Task.Run(() => handleHttpContextAsync(context, cancellationToken), CancellationToken.None);
        }
    }

    private async Task handleHttpContextAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            var path = request.Url?.AbsolutePath ?? string.Empty;
            var normalizedRequestPath = path.Length > 1 ? path.TrimEnd('/') : path;

            if (!string.Equals(normalizedRequestPath, normalizedEndpointPath, StringComparison.Ordinal))
            {
                response.StatusCode = (int)HttpStatusCode.NotFound;
                response.Close();
                return;
            }

            if (string.Equals(request.HttpMethod, "DELETE", StringComparison.OrdinalIgnoreCase))
            {
                await handleDeleteAsync(request, response).ConfigureAwait(false);
                return;
            }

            if (string.Equals(request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
                response.Headers["Allow"] = "POST, DELETE";
                response.Close();
                return;
            }

            if (!string.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
                response.Headers["Allow"] = "POST, DELETE";
                response.Close();
                return;
            }

            await handlePostAsync(request, response, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            safeCloseResponse(response, HttpStatusCode.ServiceUnavailable);
        }
        catch (Exception ex)
        {
            if (logger is not null)
                logRequestError(logger, ex);

            safeCloseResponse(response, HttpStatusCode.InternalServerError);
        }
    }

    private async Task handleDeleteAsync(HttpListenerRequest request, HttpListenerResponse response)
    {
        var sessionId = request.Headers[session_id_header];

        if (!string.IsNullOrWhiteSpace(sessionId) && sessions.TryRemove(sessionId, out var existing))
        {
            await existing.DisposeAsync().ConfigureAwait(false);
            response.StatusCode = (int)HttpStatusCode.OK;
        }
        else
        {
            response.StatusCode = (int)HttpStatusCode.NotFound;
        }

        response.Close();
    }

    private async Task handlePostAsync(
        HttpListenerRequest request,
        HttpListenerResponse response,
        CancellationToken cancellationToken)
    {
        JsonRpcMessage? message;

        try
        {
            message = await JsonSerializer.DeserializeAsync(
                request.InputStream,
                json_rpc_message_type_info,
                cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            response.StatusCode = (int)HttpStatusCode.BadRequest;
            response.Close();
            return;
        }

        if (message is null)
        {
            response.StatusCode = (int)HttpStatusCode.BadRequest;
            response.Close();
            return;
        }

        var sessionId = request.Headers[session_id_header];
        ActiveSession activeSession;

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            if (message is JsonRpcRequest { Method: "initialize" })
            {
                activeSession = createSession(Guid.NewGuid().ToString("N"));
            }
            else
            {
                activeSession = await createRehydratedSessionAsync(Guid.NewGuid().ToString("N"), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        else if (!sessions.TryGetValue(sessionId, out var existingSession))
        {
            activeSession = message is JsonRpcRequest { Method: "initialize" }
                ? createSession(sessionId)
                : await createRehydratedSessionAsync(sessionId, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            activeSession = existingSession;
        }

        if (message is JsonRpcRequest { Method: "initialize" } initializeRequest)
            tryRecordClientInfo(initializeRequest);

        response.Headers[session_id_header] = activeSession.SessionId;

        if (message is JsonRpcRequest rpcRequest)
        {
            var rpcResponse = await activeSession.Transport
                .SendRequestAsync(rpcRequest, cancellationToken)
                .ConfigureAwait(false);

            var payload = JsonSerializer.SerializeToUtf8Bytes(rpcResponse, json_rpc_message_type_info);
            response.StatusCode = (int)HttpStatusCode.OK;
            response.ContentType = "application/json";
            response.ContentEncoding = Encoding.UTF8;
            response.ContentLength64 = payload.Length;
            await response.OutputStream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            response.Close();
            return;
        }

        await activeSession.Transport.PostNotificationAsync(message, cancellationToken).ConfigureAwait(false);
        response.StatusCode = (int)HttpStatusCode.Accepted;
        response.Close();
    }

    private ActiveSession createSession(string sessionId)
    {
        var transport = new StreamableHttpSessionTransport(sessionId);
        var mcpOptions = new McpServerOptions
        {
            ServerInfo = new Implementation
            {
                Name = options.ServerName,
                Version = options.ServerVersion,
            },
            Handlers = new McpServerHandlers
            {
                ListToolsHandler = handleListToolsAsync,
                CallToolHandler = handleCallToolAsync,
            },
        };

        var server = McpServer.Create(transport, mcpOptions, loggerFactory);
        var cts = new CancellationTokenSource();
        var token = cts.Token;
        var runTask = Task.Run(() => server.RunAsync(token), CancellationToken.None);
        var active = new ActiveSession(sessionId, transport, server, cts, runTask);
        sessions[sessionId] = active;
        return active;
    }

    private async Task<ActiveSession> createRehydratedSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var active = createSession(sessionId);

        var initParams = JsonElement.Parse(
            """{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"rehydrated-client","version":"1.0.0"}}""");

        var initRequest = new JsonRpcRequest
        {
            Id = new RequestId("__rehydrate_init__"),
            Method = "initialize",
            Params = JsonSerializer.SerializeToNode(initParams, McpJsonUtilities.DefaultOptions.GetTypeInfo<JsonElement>()),
        };

        _ = await active.Transport.SendRequestAsync(initRequest, cancellationToken).ConfigureAwait(false);

        var initializedNotification = new JsonRpcNotification
        {
            Method = "notifications/initialized",
        };

        await active.Transport.PostNotificationAsync(initializedNotification, cancellationToken).ConfigureAwait(false);
        return active;
    }

    private ValueTask<ListToolsResult> handleListToolsAsync(
        RequestContext<ListToolsRequestParams> _,
        CancellationToken __)
        => ValueTask.FromResult(new ListToolsResult { Tools = protocolTools });

    private async ValueTask<CallToolResult> handleCallToolAsync(
        RequestContext<CallToolRequestParams> request,
        CancellationToken cancellationToken)
    {
        var toolName = request.Params?.Name;
        var startTimestamp = Stopwatch.GetTimestamp();

        if (string.IsNullOrWhiteSpace(toolName) || !toolMap.TryGetValue(toolName, out var tool))
        {
            var unknownDurationMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            activityTracker.RecordToolCall(toolName ?? "(unknown)", null, unknownDurationMs, isError: true);

            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = $"Unknown tool '{toolName}'." }],
            };
        }

        JsonElement? arguments = convertArguments(request.Params?.Arguments);

        DevToolsMcpToolResult toolResult;

        try
        {
            toolResult = await tool.Handler(arguments, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            toolResult = DevToolsMcpToolResult.Error($"Tool '{toolName}' failed: {ex.Message}");
        }

        var durationMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        activityTracker.RecordToolCall(toolName, arguments?.GetRawText(), durationMs, toolResult.IsError);

        return toProtocolCallToolResult(toolResult);
    }

    private void tryRecordClientInfo(JsonRpcRequest initializeRequest)
    {
        try
        {
            var clientName = initializeRequest.Params?["clientInfo"]?["name"]?.GetValue<string>();
            activityTracker.RecordClientName(clientName);
        }
        catch (InvalidOperationException)
        {
            // Ignore malformed or non-string clientInfo.name values.
        }
    }

    private static CallToolResult toProtocolCallToolResult(DevToolsMcpToolResult result)
    {
        var blocks = new List<ContentBlock>(2);

        if (result.ImageBytes is { } imageBytes && !string.IsNullOrWhiteSpace(result.ImageMimeType))
            blocks.Add(ImageContentBlock.FromBytes(imageBytes, result.ImageMimeType));

        if (result.Text is not null)
            blocks.Add(new TextContentBlock { Text = result.Text });

        return new CallToolResult
        {
            IsError = result.IsError,
            Content = blocks,
        };
    }

    private static JsonElement? convertArguments(IDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null || arguments.Count == 0)
            return null;

        var buffer = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();

            foreach (var kvp in arguments)
            {
                writer.WritePropertyName(kvp.Key);
                kvp.Value.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private static (List<Tool> ProtocolTools, Dictionary<string, DevToolsMcpTool> ToolMap) buildToolRegistry(
        DevToolsSession session,
        IReadOnlyList<IDevToolsMcpToolProvider>? additionalProviders)
    {
        var tools = new List<Tool>(16);
        var map = new Dictionary<string, DevToolsMcpTool>(StringComparer.Ordinal);

        addProviderTools(new CoreDevToolsToolProvider(session), tools, map);

        if (additionalProviders is { Count: > 0 })
        {
            for (var i = 0; i < additionalProviders.Count; i++)
                addProviderTools(additionalProviders[i], tools, map);
        }

        return (tools, map);
    }

    private static void addProviderTools(
        IDevToolsMcpToolProvider provider,
        List<Tool> protocolTools,
        Dictionary<string, DevToolsMcpTool> toolMap)
    {
        var contributed = provider.GetTools();

        for (var i = 0; i < contributed.Count; i++)
        {
            var tool = contributed[i];

            if (!toolMap.TryAdd(tool.Name, tool))
                throw new InvalidOperationException($"Duplicate MCP tool registration '{tool.Name}'.");

            protocolTools.Add(new Tool
            {
                Name = tool.Name,
                Description = tool.Description,
                InputSchema = tool.InputSchema,
                Annotations = new ToolAnnotations
                {
                    ReadOnlyHint = tool.ReadOnly,
                },
            });
        }
    }

    private static int reserveEphemeralLoopbackPort()
    {
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        return ((IPEndPoint)tcp.LocalEndpoint).Port;
    }

    private static void safeCloseResponse(HttpListenerResponse response, HttpStatusCode statusCode)
    {
        try
        {
            response.StatusCode = (int)statusCode;
            response.Close();
        }
        catch
        {
            // Ignore errors closing already-aborted HTTP responses.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "DevTools MCP server listening on http://127.0.0.1:{Port}{Path}")]
    private static partial void logServerStarted(ILogger logger, int port, string path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled error processing DevTools MCP HTTP request")]
    private static partial void logRequestError(ILogger logger, Exception exception);

    private sealed class ActiveSession(
        string sessionId,
        StreamableHttpSessionTransport transport,
        McpServer server,
        CancellationTokenSource cts,
        Task runTask) : IAsyncDisposable
    {
        public string SessionId { get; } = sessionId;

        public StreamableHttpSessionTransport Transport { get; } = transport;

        public async ValueTask DisposeAsync()
        {
            await cts.CancelAsync().ConfigureAwait(false);
            await Transport.DisposeAsync().ConfigureAwait(false);

            try
            {
                await runTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            await server.DisposeAsync().ConfigureAwait(false);
            cts.Dispose();
        }
    }
}
