using System.Globalization;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.VisualTests;
using kajarlabs.Framework.Testing.Browser;
using kajarlabs.Framework.Testing.Browser.Mcp;

TimeSpan? autoExitAfter = null;
int? mcpPort = null;

var envMcpPort = Environment.GetEnvironmentVariable("KAJARLABS_MCP_PORT");
if (!string.IsNullOrWhiteSpace(envMcpPort)
    && int.TryParse(envMcpPort, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedEnvPort)
    && parsedEnvPort is >= 0 and <= 65535)
{
    mcpPort = parsedEnvPort;
}

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--duration"
        && i + 1 < args.Length
        && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
        && seconds > 0)
    {
        autoExitAfter = TimeSpan.FromSeconds(seconds);
        i++;
    }
    else if (args[i] == "--mcp-port"
             && i + 1 < args.Length
             && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCliPort)
             && parsedCliPort is >= 0 and <= 65535)
    {
        mcpPort = parsedCliPort;
        i++;
    }
}

using var logSink = mcpPort.HasValue ? new RingBufferLogSink(512) : null;

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "VisualTests",
    WindowTitle = "kajarlabs.Framework - Visual Test Browser",
    WindowWidth = 1280,
    WindowHeight = 800,
    Resizable = true,
    AdditionalLogSinks = logSink is not null ? [logSink] : null,
});

using var devToolsSession = mcpPort.HasValue ? new DevToolsSession(host, logSink) : null;
await using var mcpServer = mcpPort is { } port && devToolsSession is not null
    ? new DevToolsMcpServer(
        devToolsSession,
        new DevToolsMcpServerOptions
        {
            Port = port,
            ServerName = "kajarlabs.Framework.VisualTests",
            AdditionalToolProviders = [new TestBrowserMcpToolProvider(devToolsSession)],
        },
        host.LoggerFactory)
    : null;

ConsoleCancelEventHandler onCancelKeyPress = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    host.Exit();
};

Console.CancelKeyPress += onCancelKeyPress;

try
{
    mcpServer?.Start();

    using var game = new TestBrowserGame(
        VisualTestScenesRegistry.CreateRegistry(),
        new TestBrowserOptions
        {
            AutoRunOnSelect = false,
            InitialSceneName = "Anchoring & Layout",
            AutoExitAfter = autoExitAfter,
        });
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
