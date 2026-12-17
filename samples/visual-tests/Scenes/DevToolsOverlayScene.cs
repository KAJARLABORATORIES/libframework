using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.DevTools.UI;
using kajarlabs.Framework.Logging;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.VisualTests.Scenes;

/// <summary>
/// Visual test verifying <see cref="DevToolsOverlay"/> floating pill positioning, auto-fade,
/// drawer open/close, height modes, and the live <see cref="DevToolsTab.Stats"/> view.
/// </summary>
[TestScene(Name = "DevTools Overlay (Shell & Stats)", Group = "DevTools")]
public sealed partial class DevToolsOverlayScene : TestScene
{
    [Resolved]
    private GameHost host = null!;

    private RingBufferLogSink? logSink;
    private DevToolsSession? devToolsSession;
    private DevToolsOverlay? overlay;

    /// <summary>
    /// Initializes a new instance of the <see cref="DevToolsOverlayScene"/> class.
    /// </summary>
    public DevToolsOverlayScene()
    {
        AddStep("Mount DevTools overlay (collapsed pill)", () =>
        {
            disposeSession();
            Clear();

            logSink = new RingBufferLogSink(64);
            var warnMsg = new LogMessage(DateTimeOffset.UtcNow, LogLevel.Warning, "TextureCache", default, "Demo warning", null);
            var errMsg = new LogMessage(DateTimeOffset.UtcNow, LogLevel.Error, "ShaderLoader", default, "Demo error", null);
            logSink.Write(in warnMsg);
            logSink.Write(in errMsg);

            devToolsSession = new DevToolsSession(host, logSink);

            Add(new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(280f, 120f),
                Color = Color4.FromRgba(0x1F6FEBFF),
            });

            overlay = new DevToolsOverlay(
                devToolsSession,
                new DevToolsOverlayOptions
                {
                    PillPosition = DevToolsPillPosition.BottomCenter,
                    EnablePillAutoFade = true,
                    IdlePillOpacity = 0.45f,
                    RefreshIntervalMs = 100.0,
                    McpActivityFeed = new DemoMcpFeed(),
                });

            Add(overlay);
        });

        AddStep("Cycle pill position to TopRight", () =>
        {
            overlay?.SetPillPosition(DevToolsPillPosition.TopRight);
        });

        AddAssert("Pill moved to TopRight", () => overlay?.PillPosition == DevToolsPillPosition.TopRight);

        AddStep("Open unified drawer on Stats tab", () =>
        {
            overlay?.SetPillPosition(DevToolsPillPosition.BottomCenter);
            overlay?.OpenDrawer(DevToolsTab.Stats);
        });

        AddAssert("Drawer is open on Stats tab", () => overlay is { IsDrawerOpen: true, ActiveTab: DevToolsTab.Stats });

        AddStep("Toggle tall drawer mode", () =>
        {
            overlay?.ToggleDrawerHeight();
        });

        AddAssert("Drawer is in tall mode", () => overlay is { IsTallMode: true });
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            disposeSession();

        base.Dispose(disposing);
    }

    private void disposeSession()
    {
        devToolsSession?.Dispose();
        devToolsSession = null;
        logSink?.Dispose();
        logSink = null;
        overlay = null;
    }

    private sealed class DemoMcpFeed : IDevToolsMcpActivityFeed
    {
        public McpActivitySnapshot GetSnapshot(long? afterSequenceId = null, int maxCount = 100)
            => new(
                IsRunning: true,
                EndpointUri: "http://127.0.0.1:45678/mcp",
                ActiveSessionCount: 1,
                LastClientName: "antigravity",
                TotalCalls: 4,
                LatestSequenceId: 4,
                Capacity: 64,
                Calls: []);

        public void ClearHistory()
        {
        }
    }
}
