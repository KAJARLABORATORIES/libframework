using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.Logging;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class DevToolsChecks
{
    public static void Run()
    {
        var png = PngEncoder.EncodeRgba8(2, 2, new byte[16]);
        if (png.Length < 24 || png[0] != 0x89 || png[1] != 0x50)
            throw new InvalidOperationException("PngEncoder did not produce a valid PNG header under NativeAOT.");

        using var sink = new RingBufferLogSink(16);
        var options = new HostOptions
        {
            UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-aot-devtools-{Guid.NewGuid():N}"),
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            MinimumLogLevel = LogLevel.Information,
            AdditionalLogSinks = [sink],
        };

        try
        {
            using var host = new HeadlessGameHost(options);
            using var session = new DevToolsSession(host, sink);
            var game = new AotDevToolsProbeGame(session);

            host.RunFrames(game, 2);

            if (game.VisitedNodes < 2)
                throw new InvalidOperationException("DevToolsSession scene graph snapshot failed under NativeAOT.");

            var logs = session.GetLogs();
            if (logs.TotalWritten == 0)
                throw new InvalidOperationException("RingBufferLogSink did not record logs under NativeAOT.");
        }
        finally
        {
            if (Directory.Exists(options.UserDataPath))
                Directory.Delete(options.UserDataPath, recursive: true);
        }

        Console.WriteLine("kajarlabs.Framework.DevTools (DevToolsSession, RingBufferLogSink, PngEncoder) verified under NativeAOT.");
    }

    private sealed class AotDevToolsProbeGame(DevToolsSession session) : Game
    {
        private bool checkedOnce;

        public int VisitedNodes { get; private set; }

        protected override void Load()
        {
            base.Load();
            Root.Add(new Box { Size = new System.Numerics.Vector2(32f, 32f) });
        }

        protected override void Update()
        {
            base.Update();

            if (!checkedOnce)
            {
                checkedOnce = true;
                var tree = session.GetSceneTreeAsync().GetAwaiter().GetResult();
                VisitedNodes = tree?.TotalVisitedNodes ?? 0;
                _ = session.GetFrameStats();
                _ = session.GetAudioState();
            }
        }
    }
}
