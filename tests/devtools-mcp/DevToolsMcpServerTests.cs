using System.Net;
using System.Numerics;
using System.Text;
using System.Text.Json;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace kajarlabs.Framework.DevTools.Mcp.Tests;

[Collection("SDL")]
public sealed class DevToolsMcpServerTests
{
    [Fact]
    public async Task StartFollowedImmediatelyByStopAsync_DoesNotThrow()
    {
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host);

        for (var i = 0; i < 10; i++)
        {
            await using var server = new DevToolsMcpServer(session, new DevToolsMcpServerOptions { Port = 0 });
            server.Start();
            await server.StopAsync();
        }
    }

    [Fact]
    public async Task StaleSessionIdAfterServerRestart_AutoRehydratesAndServesToolsCall()
    {
        var ct = TestContext.Current.CancellationToken;
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host);
        await using var server = new DevToolsMcpServer(session, new DevToolsMcpServerOptions { Port = 0 });
        server.Start();

        using var http = new HttpClient();
        const string stale_session_id = "stale-session-from-previous-game-run";

        using var listRequest = new HttpRequestMessage(HttpMethod.Post, server.EndpointUri);
        listRequest.Headers.Add("Mcp-Session-Id", stale_session_id);
        listRequest.Content = new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""",
            Encoding.UTF8,
            "application/json");

        using var listResponse = await http.SendAsync(listRequest, ct);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.Equal(stale_session_id, listResponse.Headers.GetValues("Mcp-Session-Id").Single());
        var listBody = await listResponse.Content.ReadAsStringAsync(ct);
        Assert.Contains("capture_screenshot", listBody, StringComparison.Ordinal);

        using var callRequest = new HttpRequestMessage(HttpMethod.Post, server.EndpointUri);
        callRequest.Headers.Add("Mcp-Session-Id", stale_session_id);
        callRequest.Content = new StringContent(
            """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_frame_stats","arguments":{}}}""",
            Encoding.UTF8,
            "application/json");

        using var callResponse = await http.SendAsync(callRequest, ct);
        Assert.Equal(HttpStatusCode.OK, callResponse.StatusCode);
        var callBody = await callResponse.Content.ReadAsStringAsync(ct);
        Assert.Contains("updateThread", callBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OfficialMcpClient_InteractsWithLiveHeadlessHostOverStreamableHttp()
    {
        var ct = TestContext.Current.CancellationToken;
        using var logSink = new RingBufferLogSink(64);
        var options = new HostOptions
        {
            UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-mcp-test-{Guid.NewGuid():N}"),
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            MinimumLogLevel = LogLevel.Information,
            AdditionalLogSinks = [logSink],
        };

        try
        {
            using var host = new HeadlessGameHost(options);
            using var session = new DevToolsSession(host, logSink);
            using var loadedSignal = new ManualResetEventSlim(false);
            var game = new McpProbeGame(loadedSignal);

            await using var server = new DevToolsMcpServer(
                session,
                new DevToolsMcpServerOptions
                {
                    Port = 0,
                    AdditionalToolProviders = [new CustomImageToolProvider()],
                });

            server.Start();
            Assert.True(server.IsRunning);
            Assert.NotNull(server.EndpointUri);

            var runTask = Task.Run(() => host.Run(game), ct);

            try
            {
                Assert.True(loadedSignal.Wait(TimeSpan.FromSeconds(5), ct));

                await using var client = await McpClient.CreateAsync(
                    new HttpClientTransport(new HttpClientTransportOptions
                    {
                        Endpoint = server.EndpointUri,
                    }),
                    cancellationToken: ct);

                // 1. Verify tools/list exposes all 8 core tools + custom provider tool.
                var tools = await client.ListToolsAsync(cancellationToken: ct);
                Assert.Contains(tools, static t => t.Name == "get_scene_tree");
                Assert.Contains(tools, static t => t.Name == "find_drawables");
                Assert.Contains(tools, static t => t.Name == "inspect_drawable");
                Assert.Contains(tools, static t => t.Name == "capture_screenshot");
                Assert.Contains(tools, static t => t.Name == "get_logs");
                Assert.Contains(tools, static t => t.Name == "get_frame_stats");
                Assert.Contains(tools, static t => t.Name == "get_audio_state");
                Assert.Contains(tools, static t => t.Name == "send_input");
                Assert.Contains(tools, static t => t.Name == "test_png_image");

                // 2. get_scene_tree
                var treeResult = await client.CallToolAsync("get_scene_tree", cancellationToken: ct);
                Assert.NotEqual(true, treeResult.IsError);
                var treeJson = Assert.IsType<TextContentBlock>(treeResult.Content[0]).Text;
                using (var doc = JsonDocument.Parse(treeJson))
                {
                    Assert.Equal(nameof(McpProbeGame), doc.RootElement.GetProperty("gameTypeName").GetString());
                    Assert.True(doc.RootElement.GetProperty("totalVisitedNodes").GetInt32() >= 3);
                }

                // 3. find_drawables + inspect_drawable
                var findResult = await client.CallToolAsync(
                    "find_drawables",
                    new Dictionary<string, object?> { ["typeNameContains"] = nameof(Box) },
                    cancellationToken: ct);
                Assert.NotEqual(true, findResult.IsError);
                var findJson = Assert.IsType<TextContentBlock>(findResult.Content[0]).Text;
                long boxId;
                using (var doc = JsonDocument.Parse(findJson))
                {
                    Assert.Equal(1, doc.RootElement.GetArrayLength());
                    boxId = doc.RootElement[0].GetProperty("id").GetInt64();
                }

                var inspectResult = await client.CallToolAsync(
                    "inspect_drawable",
                    new Dictionary<string, object?> { ["drawableId"] = boxId },
                    cancellationToken: ct);
                Assert.NotEqual(true, inspectResult.IsError);
                var inspectJson = Assert.IsType<TextContentBlock>(inspectResult.Content[0]).Text;
                using (var doc = JsonDocument.Parse(inspectJson))
                {
                    Assert.Equal(nameof(Box), doc.RootElement.GetProperty("typeName").GetString());
                    Assert.Equal(150f, doc.RootElement.GetProperty("sizeX").GetSingle());
                }

                // 4. get_logs
                var logsResult = await client.CallToolAsync(
                    "get_logs",
                    new Dictionary<string, object?> { ["minLevel"] = "Information" },
                    cancellationToken: ct);
                Assert.NotEqual(true, logsResult.IsError);
                var logsJson = Assert.IsType<TextContentBlock>(logsResult.Content[0]).Text;
                Assert.Contains("MCP probe ready", logsJson, StringComparison.Ordinal);

                // 5. get_frame_stats & get_audio_state
                var statsResult = await client.CallToolAsync("get_frame_stats", cancellationToken: ct);
                Assert.NotEqual(true, statsResult.IsError);
                Assert.Contains("updateThread", Assert.IsType<TextContentBlock>(statsResult.Content[0]).Text, StringComparison.Ordinal);

                var audioResult = await client.CallToolAsync("get_audio_state", cancellationToken: ct);
                Assert.NotEqual(true, audioResult.IsError);
                Assert.Contains("McpBus", Assert.IsType<TextContentBlock>(audioResult.Content[0]).Text, StringComparison.Ordinal);

                // 6. send_input -> verify scene receives click, key, and text
                var clickResult = await client.CallToolAsync(
                    "send_input",
                    new Dictionary<string, object?> { ["action"] = "mouse_click", ["x"] = 20, ["y"] = 20 },
                    cancellationToken: ct);
                Assert.NotEqual(true, clickResult.IsError);

                var keyResult = await client.CallToolAsync(
                    "send_input",
                    new Dictionary<string, object?> { ["action"] = "key_down", ["key"] = "M" },
                    cancellationToken: ct);
                Assert.NotEqual(true, keyResult.IsError);

                var textResult = await client.CallToolAsync(
                    "send_input",
                    new Dictionary<string, object?> { ["action"] = "text_input", ["text"] = "mcp" },
                    cancellationToken: ct);
                Assert.NotEqual(true, textResult.IsError);

                Assert.True(SpinWait.SpinUntil(() => game.Clicked && game.KeyPressed && game.TypedText == "mcp", TimeSpan.FromSeconds(5)));

                // 7. capture_screenshot returns structured error in headless NullRenderer
                var screenshotResult = await client.CallToolAsync("capture_screenshot", cancellationToken: ct);
                Assert.Equal(true, screenshotResult.IsError);

                // 8. Custom image tool verifies native MCP ImageContentBlock round-trip
                var imageResult = await client.CallToolAsync("test_png_image", cancellationToken: ct);
                Assert.NotEqual(true, imageResult.IsError);
                var imageBlock = Assert.IsType<ImageContentBlock>(imageResult.Content[0]);
                Assert.Equal("image/png", imageBlock.MimeType);
                var decoded = imageBlock.DecodedData;
                Assert.True(decoded.Length > 24);
                Assert.Equal(0x89, decoded.Span[0]);
                Assert.Equal(0x50, decoded.Span[1]);

                // 9. Verify live ActivityFeed tracked sessions, client name, tool calls, and errors
                var activity = server.ActivityFeed.GetSnapshot();
                Assert.True(activity.IsRunning);
                Assert.Equal(server.EndpointUri.ToString(), activity.EndpointUri);
                Assert.True(activity.ActiveSessionCount >= 1);
                Assert.False(string.IsNullOrWhiteSpace(activity.LastClientName));
                Assert.True(activity.TotalCalls >= 10);
                Assert.Contains(activity.Calls, static c => c.ToolName == "get_scene_tree" && !c.IsError && c.DurationMs >= 0);
                Assert.Contains(activity.Calls, static c => c.ToolName == "capture_screenshot" && c.IsError);
                Assert.Contains(activity.Calls, static c => c.ToolName == "find_drawables" && c.ArgumentsSummary is not null);

                var incremental = server.ActivityFeed.GetSnapshot(afterSequenceId: activity.LatestSequenceId - 2);
                Assert.Equal(2, incremental.Calls.Count);

                server.ActivityFeed.ClearHistory();
                var cleared = server.ActivityFeed.GetSnapshot();
                Assert.Empty(cleared.Calls);
                Assert.Equal(activity.TotalCalls, cleared.TotalCalls);
            }
            finally
            {
                host.Exit();
                await runTask;
            }
        }
        finally
        {
            if (Directory.Exists(options.UserDataPath))
                Directory.Delete(options.UserDataPath, recursive: true);
        }
    }

    private sealed class CustomImageToolProvider : IDevToolsMcpToolProvider
    {
        public IReadOnlyList<DevToolsMcpTool> GetTools()
            =>
            [
                new DevToolsMcpTool(
                    name: "test_png_image",
                    description: "Returns a synthetic 2x2 PNG image block.",
                    inputSchemaJson: """{"type":"object","properties":{}}""",
                    handler: static (_, _) =>
                    {
                        var png = PngEncoder.EncodeRgba8(2, 2, new byte[16]);
                        return Task.FromResult(DevToolsMcpToolResult.FromImage(png, "image/png"));
                    },
                    readOnly: true),
            ];
    }

    private sealed class McpProbeGame(ManualResetEventSlim loadedSignal) : Game
    {
        private readonly ProbeTarget target = new();

        public bool Clicked => target.Clicked;

        public bool KeyPressed => target.KeyPressed;

        public string TypedText => target.TypedText;

        protected override void Load()
        {
            base.Load();
            Host.Audio.Mixer.CreateBus("McpBus", Host.Audio.Mixer.Master);
            Host.Logger.LogInformation("MCP probe ready");

            Root.Add(target);
            Root.Add(new Box
            {
                Position = new Vector2(5f, 10f),
                Size = new Vector2(150f, 60f),
            });

            loadedSignal.Set();
        }
    }

    private sealed class ProbeTarget : Drawable
    {
        public ProbeTarget()
        {
            RelativeSizeAxes = Axes.Both;
            Size = Vector2.One;
        }

        public override bool AcceptsFocus => true;

        public bool Clicked { get; private set; }

        public bool KeyPressed { get; private set; }

        public string TypedText { get; private set; } = string.Empty;

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            Clicked = true;
            return true;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.M)
                KeyPressed = true;

            return true;
        }

        protected override bool OnTextInput(TextInputEvent e)
        {
            TypedText += e.Text;
            return true;
        }
    }
}
