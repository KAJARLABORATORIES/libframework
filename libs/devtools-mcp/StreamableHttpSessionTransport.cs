using System.Collections.Concurrent;
using System.Threading.Channels;
using ModelContextProtocol.Protocol;

namespace kajarlabs.Framework.DevTools.Mcp;

/// <summary>
/// Per-session <see cref="ITransport"/> bridging HTTP POST JSON-RPC requests and responses
/// to a dedicated <see cref="ModelContextProtocol.Server.McpServer"/> instance.
/// </summary>
internal sealed class StreamableHttpSessionTransport : ITransport
{
    private readonly Channel<JsonRpcMessage> incomingChannel = Channel.CreateUnbounded<JsonRpcMessage>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

    private readonly ConcurrentDictionary<RequestId, TaskCompletionSource<JsonRpcMessage>> pendingRequests = new();
    private int disposed;

    public StreamableHttpSessionTransport(string sessionId)
    {
        SessionId = sessionId;
    }

    public string? SessionId { get; }

    public ChannelReader<JsonRpcMessage> MessageReader => incomingChannel.Reader;

    public async Task<JsonRpcMessage> SendRequestAsync(JsonRpcRequest request, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        var tcs = new TaskCompletionSource<JsonRpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (!pendingRequests.TryAdd(request.Id, tcs))
            throw new InvalidOperationException($"Duplicate pending JSON-RPC request ID '{request.Id}'.");

        try
        {
            await incomingChannel.Writer.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            return await tcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            pendingRequests.TryRemove(request.Id, out _);
        }
    }

    public ValueTask PostNotificationAsync(JsonRpcMessage message, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        return incomingChannel.Writer.WriteAsync(message, cancellationToken);
    }

    public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default)
    {
        if (message is JsonRpcResponse response && pendingRequests.TryRemove(response.Id, out var responseTcs))
        {
            responseTcs.TrySetResult(response);
            return Task.CompletedTask;
        }

        if (message is JsonRpcError error && pendingRequests.TryRemove(error.Id, out var errorTcs))
        {
            errorTcs.TrySetResult(error);
            return Task.CompletedTask;
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return ValueTask.CompletedTask;

        incomingChannel.Writer.TryComplete();

        foreach (var kvp in pendingRequests)
        {
            if (pendingRequests.TryRemove(kvp.Key, out var tcs))
                tcs.TrySetCanceled();
        }

        return ValueTask.CompletedTask;
    }
}
