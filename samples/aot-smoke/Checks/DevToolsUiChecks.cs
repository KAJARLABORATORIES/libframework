using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.UI;
using kajarlabs.Framework.Platform;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class DevToolsUiChecks
{
    public static void Run()
    {
        using var sink = new RingBufferLogSink(16);
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host, sink);
        var game = new AotDevToolsUiGame(session);

        host.RunFrames(game, 2);

        if (!game.OverlayVerified)
            throw new InvalidOperationException("DevToolsOverlay verification failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework.DevTools.UI (DevToolsOverlay, FloatingPill, StatsTab) verified under NativeAOT.");
    }

    private sealed class AotDevToolsUiGame(DevToolsSession session) : Game
    {
        private DevToolsOverlay? overlay;

        public bool OverlayVerified { get; private set; }

        protected override void Load()
        {
            base.Load();
            overlay = new DevToolsOverlay(session, new DevToolsOverlayOptions { StartOpen = true });
            Root.Add(overlay);
        }

        protected override void Update()
        {
            base.Update();

            if (overlay is { IsDrawerOpen: true, ActiveTab: DevToolsTab.Stats })
                OverlayVerified = true;
        }
    }
}
