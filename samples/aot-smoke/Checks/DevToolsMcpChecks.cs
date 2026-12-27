using System.Text.Json;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;
using kajarlabs.Framework.Platform;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class DevToolsMcpChecks
{
    public static void Run()
    {
        using var sink = new RingBufferLogSink(16);
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host, sink);
        using var server = new DevToolsMcpServer(session, new DevToolsMcpServerOptions { Port = 0 });

        var statsJson = JsonSerializer.Serialize(
            session.GetFrameStats(),
            DevToolsMcpJsonContext.Default.FrameStatsSnapshot);

        if (!statsJson.Contains("updateThread", StringComparison.Ordinal))
            throw new InvalidOperationException("DevToolsMcpJsonContext serialization failed under NativeAOT.");

        server.Start();

        if (!server.IsRunning || server.EndpointUri is null)
            throw new InvalidOperationException("DevToolsMcpServer failed to start under NativeAOT.");

        server.StopAsync().GetAwaiter().GetResult();

        Console.WriteLine("kajarlabs.Framework.DevTools.Mcp (DevToolsMcpServer, Streamable HTTP, source-generated JSON) verified under NativeAOT.");
    }
}
