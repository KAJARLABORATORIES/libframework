using System.Numerics;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.DevTools.UI;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Logging;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools.UI.Tests;

[Collection("SDL")]
public sealed class DevToolsOverlayTests
{
    [Fact]
    public void Overlay_StartsCollapsedWithAutoFadePill_AndTogglesViaApiAndHotkeys()
    {
        using var logSink = new RingBufferLogSink(32);
        using var host = new HeadlessGameHost(new HostOptions
        {
            UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-dtui-{Guid.NewGuid():N}"),
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            AdditionalLogSinks = [logSink],
        });

        try
        {
            using var session = new DevToolsSession(host, logSink);
            var mcpFeed = new FakeMcpFeed();
            var game = new OverlayProbeGame(session, mcpFeed, host);

            host.RunFrames(game, 6);

            Assert.NotNull(game.Overlay);
            Assert.True(game.InitialCollapsedVerified);
            Assert.True(game.OpenedViaF12Verified);
            Assert.True(game.TallModeVerified);
            Assert.True(game.PositionCycleVerified);
            Assert.True(game.HiddenViaShiftF12Verified);
        }
        finally
        {
            if (Directory.Exists(host.Options.UserDataPath))
                Directory.Delete(host.Options.UserDataPath, recursive: true);
        }
    }

    [Fact]
    public void Overlay_SetPillPosition_UpdatesAllSixAnchorsAndAutoFade()
    {
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host);
        var overlay = new DevToolsOverlay(session, new DevToolsOverlayOptions
        {
            PillPosition = DevToolsPillPosition.BottomCenter,
            EnablePillAutoFade = true,
            IdlePillOpacity = 0.35f,
        });

        Assert.Equal(Anchor.BottomCentre, overlay.FloatingPill.Anchor);
        Assert.Equal(0.35f, overlay.FloatingPill.Alpha, 3);

        overlay.SetPillPosition(DevToolsPillPosition.BottomLeft);
        Assert.Equal(Anchor.BottomLeft, overlay.FloatingPill.Anchor);

        overlay.SetPillPosition(DevToolsPillPosition.BottomRight);
        Assert.Equal(Anchor.BottomRight, overlay.FloatingPill.Anchor);

        overlay.SetPillPosition(DevToolsPillPosition.TopLeft);
        Assert.Equal(Anchor.TopLeft, overlay.FloatingPill.Anchor);

        overlay.SetPillPosition(DevToolsPillPosition.TopCenter);
        Assert.Equal(Anchor.TopCentre, overlay.FloatingPill.Anchor);

        overlay.SetPillPosition(DevToolsPillPosition.TopRight);
        Assert.Equal(Anchor.TopRight, overlay.FloatingPill.Anchor);

        overlay.TogglePillAutoFade();
        Assert.False(overlay.EnablePillAutoFade);
        Assert.Equal(1.0f, overlay.FloatingPill.Alpha, 3);
    }

    [Fact]
    public void Overlay_UpdateAfterSessionDisposed_DoesNotThrow()
    {
        using var host = new HeadlessGameHost();
        var session = new DevToolsSession(host);
        var game = new DisposedSessionProbeGame(session);

        host.RunFrames(game, 5);
        Assert.True(game.SurvivedFramesAfterDispose);
    }

    private sealed class DisposedSessionProbeGame(DevToolsSession session) : Game
    {
        private int frame;

        public bool SurvivedFramesAfterDispose { get; private set; }

        protected override void Load()
        {
            base.Load();
            Root.Add(new DevToolsOverlay(session, new DevToolsOverlayOptions { StartOpen = true, RefreshIntervalMs = 1.0 }));
        }

        protected override void Update()
        {
            base.Update();
            frame++;

            if (frame == 2)
                session.Dispose();
            else if (frame >= 5)
                SurvivedFramesAfterDispose = true;
        }
    }

    private sealed class OverlayProbeGame(
        DevToolsSession session,
        IDevToolsMcpActivityFeed mcpFeed,
        GameHost host) : Game
    {
        private int frame;

        public DevToolsOverlay? Overlay { get; private set; }

        public bool InitialCollapsedVerified { get; private set; }

        public bool OpenedViaF12Verified { get; private set; }

        public bool TallModeVerified { get; private set; }

        public bool PositionCycleVerified { get; private set; }

        public bool HiddenViaShiftF12Verified { get; private set; }

        protected override void Load()
        {
            base.Load();

            var msg = new LogMessage(DateTimeOffset.UtcNow, LogLevel.Warning, "Probe", default, "warn", null);
            session.LogSink?.Write(in msg);

            Overlay = new DevToolsOverlay(
                session,
                new DevToolsOverlayOptions
                {
                    PillPosition = DevToolsPillPosition.BottomCenter,
                    EnablePillAutoFade = true,
                    IdlePillOpacity = 0.4f,
                    RefreshIntervalMs = 1.0,
                    McpActivityFeed = mcpFeed,
                });

            Root.Add(Overlay);
        }

        protected override void Update()
        {
            base.Update();
            frame++;

            if (Overlay is null)
                return;

            if (frame == 1)
            {
                InitialCollapsedVerified = !Overlay.IsDrawerOpen
                    && !Overlay.IsPillHidden
                    && Overlay.Drawer.Alpha == 0f
                    && MathF.Abs(Overlay.FloatingPill.Alpha - 0.4f) < 0.01f;

                host.InjectWindowFocus(true);
                host.InjectKeyDown(Key.F12);
                host.InjectKeyUp(Key.F12);
            }
            else if (frame == 3)
            {
                OpenedViaF12Verified = Overlay.IsDrawerOpen && Overlay.Drawer.Alpha == 1f && Overlay.FloatingPill.Alpha == 0f;

                Overlay.ToggleDrawerHeight();
                TallModeVerified = Overlay.IsTallMode;

                Overlay.CyclePillPosition();
                PositionCycleVerified = Overlay.PillPosition == DevToolsPillPosition.BottomLeft;

                host.InjectKeyDown(Key.F12, KeyModifiers.Shift);
                host.InjectKeyUp(Key.F12, KeyModifiers.Shift);
            }
            else if (frame == 5)
            {
                HiddenViaShiftF12Verified = Overlay.IsPillHidden
                    && !Overlay.IsDrawerOpen
                    && Overlay.FloatingPill.Alpha == 0f
                    && Overlay.Drawer.Alpha == 0f;
            }
        }
    }

    private sealed class FakeMcpFeed : IDevToolsMcpActivityFeed
    {
        public McpActivitySnapshot GetSnapshot(long? afterSequenceId = null, int maxCount = 100)
            => new(
                IsRunning: true,
                EndpointUri: "http://127.0.0.1:45678/mcp",
                ActiveSessionCount: 1,
                LastClientName: "antigravity",
                TotalCalls: 3,
                LatestSequenceId: 3,
                Capacity: 64,
                Calls: []);

        public void ClearHistory()
        {
        }
    }
}
