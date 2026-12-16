using System.Text.Json;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Mcp;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing.Browser.Mcp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace kajarlabs.Framework.Testing.Browser.Tests;

[Collection("SDL")]
public sealed class TestBrowserMcpToolProviderTests
{
    [Fact]
    public async Task OfficialMcpClient_DrivesTestBrowserScenesStepsAndClock()
    {
        var ct = TestContext.Current.CancellationToken;
        var registry = new TestSceneRegistry();
        registry.Register(new TestSceneDescriptor("Alpha Scene", "Demo", static () => new AlphaScene(), "First demo scene"));
        registry.Register(new TestSceneDescriptor("Beta Scene", "Demo", static () => new BetaScene(), "Second demo scene"));

        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host);
        await using var server = new DevToolsMcpServer(
            session,
            new DevToolsMcpServerOptions
            {
                Port = 0,
                AdditionalToolProviders = [new TestBrowserMcpToolProvider(session)],
            });

        server.Start();

        using var browser = new TestBrowserGame(
            registry,
            new TestBrowserOptions
            {
                AutoRunOnSelect = false,
                InitialSceneName = "Alpha Scene",
            });

        var runTask = Task.Run(() => host.Run(browser), ct);

        try
        {
            Assert.True(SpinWait.SpinUntil(() => browser.ActiveScene is not null, TimeSpan.FromSeconds(5)));

            await using var client = await McpClient.CreateAsync(
                new HttpClientTransport(new HttpClientTransportOptions
                {
                    Endpoint = server.EndpointUri!,
                }),
                cancellationToken: ct);

            // 1. tools/list includes core + TestBrowser tools.
            var tools = await client.ListToolsAsync(cancellationToken: ct);
            Assert.Contains(tools, static t => t.Name == "get_scene_tree");
            Assert.Contains(tools, static t => t.Name == "list_test_scenes");
            Assert.Contains(tools, static t => t.Name == "select_test_scene");
            Assert.Contains(tools, static t => t.Name == "get_test_scene_state");
            Assert.Contains(tools, static t => t.Name == "run_test_steps");
            Assert.Contains(tools, static t => t.Name == "step_test_scene");
            Assert.Contains(tools, static t => t.Name == "set_clock_rate");

            // 2. list_test_scenes
            var listResult = await client.CallToolAsync("list_test_scenes", cancellationToken: ct);
            Assert.NotEqual(true, listResult.IsError);
            using (var doc = JsonDocument.Parse(Assert.IsType<TextContentBlock>(listResult.Content[0]).Text))
            {
                Assert.Equal(2, doc.RootElement.GetArrayLength());
                Assert.Equal("Alpha Scene", doc.RootElement[0].GetProperty("name").GetString());
                Assert.True(doc.RootElement[0].GetProperty("isActive").GetBoolean());
            }

            // 3. select_test_scene -> Beta Scene
            var selectResult = await client.CallToolAsync(
                "select_test_scene",
                new Dictionary<string, object?> { ["name"] = "Beta Scene", ["autoRun"] = false },
                cancellationToken: ct);
            Assert.NotEqual(true, selectResult.IsError);
            using (var doc = JsonDocument.Parse(Assert.IsType<TextContentBlock>(selectResult.Content[0]).Text))
            {
                Assert.Equal("Beta Scene", doc.RootElement.GetProperty("activeSceneName").GetString());
                Assert.Equal(2, doc.RootElement.GetProperty("steps").GetArrayLength());
            }

            // 4. step_test_scene advances step 0
            var stepResult = await client.CallToolAsync("step_test_scene", cancellationToken: ct);
            Assert.NotEqual(true, stepResult.IsError);

            Assert.True(SpinWait.SpinUntil(
                () => browser.ActiveScene is BetaScene { StepOneRan: true },
                TimeSpan.FromSeconds(5)));

            // 5. run_test_steps completes all remaining steps
            var runStepsResult = await client.CallToolAsync("run_test_steps", cancellationToken: ct);
            Assert.NotEqual(true, runStepsResult.IsError);

            Assert.True(SpinWait.SpinUntil(
                () => browser.ActiveScene is BetaScene { StepTwoRan: true } beta
                      && beta.Steps.State == StepRunnerState.Completed,
                TimeSpan.FromSeconds(5)));

            // 6. get_test_scene_state reflects Completed
            var stateResult = await client.CallToolAsync("get_test_scene_state", cancellationToken: ct);
            Assert.NotEqual(true, stateResult.IsError);
            using (var doc = JsonDocument.Parse(Assert.IsType<TextContentBlock>(stateResult.Content[0]).Text))
            {
                Assert.Equal("Completed", doc.RootElement.GetProperty("runnerState").GetString());
            }

            // 7. set_clock_rate pauses clock and sets rate = 2.0
            var clockResult = await client.CallToolAsync(
                "set_clock_rate",
                new Dictionary<string, object?> { ["rate"] = 2.0, ["paused"] = true },
                cancellationToken: ct);
            Assert.NotEqual(true, clockResult.IsError);
            using (var doc = JsonDocument.Parse(Assert.IsType<TextContentBlock>(clockResult.Content[0]).Text))
            {
                Assert.Equal(2.0, doc.RootElement.GetProperty("clockRate").GetDouble());
                Assert.False(doc.RootElement.GetProperty("clockRunning").GetBoolean());
            }
        }
        finally
        {
            host.Exit();
            await runTask;
        }
    }

    private sealed class AlphaScene : TestScene
    {
        protected override void Load()
        {
            base.Load();
            AddStep("noop", static () => { });
        }
    }

    private sealed class BetaScene : TestScene
    {
        public bool StepOneRan { get; private set; }

        public bool StepTwoRan { get; private set; }

        protected override void Load()
        {
            base.Load();
            AddStep("step one", () =>
            {
                StepOneRan = true;
                Add(new Box { Size = new System.Numerics.Vector2(32f, 32f) });
            });
            AddStep("step two", () => StepTwoRan = true);
        }
    }
}
