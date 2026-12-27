using System.Numerics;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.DevTools.Snapshots;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.DevTools.Tests;

[Collection("SDL")]
public sealed class DevToolsSessionTests
{
    [Fact]
    public async Task Session_WhenHostNotRunning_ReturnsNullOrEmptySnapshotsSafely()
    {
        using var sink = new RingBufferLogSink(32);
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host, sink);

        Assert.Null(await session.GetSceneTreeAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(await session.FindDrawablesAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(await session.InspectDrawableAsync(1, TestContext.Current.CancellationToken));
        Assert.Null(await session.CaptureScreenshotPngAsync(TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => session.ExecuteOnUpdateThreadAsync(static () => 42, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Session_InspectsSceneGraph_Audio_Logs_FrameStats_AndDispatchesInput()
    {
        using var sink = new RingBufferLogSink(64);
        var options = new HostOptions
        {
            UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-devtools-{Guid.NewGuid():N}"),
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            MinimumLogLevel = LogLevel.Information,
            AdditionalLogSinks = [sink],
        };

        try
        {
            using var host = new HeadlessGameHost(options);
            using var session = new DevToolsSession(host, sink);
            var game = new ProbeGame(session);

            host.RunFrames(game, 5);

            // Scene graph snapshot & stable IDs across frames.
            Assert.NotNull(game.FirstTree);
            Assert.NotNull(game.SecondTree);
            Assert.Equal(nameof(ProbeGame), game.FirstTree.GameTypeName);
            Assert.Equal(game.FirstTree.Root.Id, game.SecondTree.Root.Id);
            Assert.True(game.FirstTree.TotalVisitedNodes >= 3);

            // Depth truncation check.
            Assert.NotNull(game.DepthZeroTree);
            Assert.True(game.DepthZeroTree.Truncated);
            Assert.Empty(game.DepthZeroTree.Root.Children);

            // FindDrawables & InspectDrawable.
            Assert.NotNull(game.BoxMatches);
            Assert.Single(game.BoxMatches);
            var boxMatch = game.BoxMatches[0];
            Assert.NotNull(game.InspectedBox);
            Assert.Equal(boxMatch.Id, game.InspectedBox.Id);
            Assert.Equal(nameof(Box), game.InspectedBox.TypeName);
            Assert.Equal(120f, game.InspectedBox.SizeX);
            Assert.Equal(80f, game.InspectedBox.SizeY);

            // Frame stats.
            Assert.NotNull(game.FrameStats);
            Assert.True(game.FrameStats.ViewportWidth > 0);
            Assert.True(game.FrameStats.ViewportHeight > 0);
            Assert.True(game.FrameStats.UpdateThread.FrameCount >= 1);

            // Audio state including custom bus.
            Assert.NotNull(game.AudioState);
            Assert.Contains(game.AudioState.Buses, static b => b.Name == "Master");
            Assert.Contains(game.AudioState.Buses, static b => b.Name == "SfxCustom" && b.ParentName == "Samples");

            // Logs captured via RingBufferLogSink.
            var logs = session.GetLogs(minLevel: LogLevel.Information);
            Assert.Contains(logs.Entries, static e => e.Message.Contains("DevTools probe loaded", StringComparison.Ordinal));

            // Headless screenshot returns null cleanly.
            Assert.Null(game.ScreenshotBytes);

            // Synthetic input dispatched through DevToolsSession reached the scene.
            Assert.True(game.Clicked);
            Assert.True(game.KeyPressed);
            Assert.Equal("ok", game.TypedText);
        }
        finally
        {
            if (Directory.Exists(options.UserDataPath))
                Directory.Delete(options.UserDataPath, recursive: true);
        }
    }

    [Fact]
    public async Task Session_DispatchesSceneQueryFromBackgroundThreadOntoUpdateThread()
    {
        using var host = new HeadlessGameHost();
        using var session = new DevToolsSession(host);
        using var loadedSignal = new ManualResetEventSlim(false);
        var game = new BackgroundProbeGame(loadedSignal);

        var runTask = Task.Run(() => host.Run(game), TestContext.Current.CancellationToken);

        try
        {
            Assert.True(loadedSignal.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

            var tree = await session.GetSceneTreeAsync(cancellationToken: TestContext.Current.CancellationToken);
            Assert.NotNull(tree);
            Assert.Equal(nameof(BackgroundProbeGame), tree.GameTypeName);
            Assert.True(tree.TotalVisitedNodes >= 2);

            var executedOnUpdateThread = await session.ExecuteOnUpdateThreadAsync(
                () => host.Threads.Update.IsCurrentThread,
                TestContext.Current.CancellationToken);
            Assert.True(executedOnUpdateThread);
        }
        finally
        {
            host.Exit();
            await runTask;
        }
    }

    private sealed class BackgroundProbeGame(ManualResetEventSlim loadedSignal) : Game
    {
        protected override void Load()
        {
            base.Load();
            Root.Add(new Box { Size = new Vector2(16f, 16f) });
            loadedSignal.Set();
        }
    }

    private sealed class ProbeGame(DevToolsSession session) : Game
    {
        private readonly InteractiveTarget target = new();
        private int frame;

        public SceneGraphSnapshot? FirstTree { get; private set; }

        public SceneGraphSnapshot? SecondTree { get; private set; }

        public SceneGraphSnapshot? DepthZeroTree { get; private set; }

        public IReadOnlyList<DrawableMatchSnapshot>? BoxMatches { get; private set; }

        public DrawableDetailSnapshot? InspectedBox { get; private set; }

        public FrameStatsSnapshot? FrameStats { get; private set; }

        public AudioStateSnapshot? AudioState { get; private set; }

        public byte[]? ScreenshotBytes { get; private set; }

        public bool Clicked => target.Clicked;

        public bool KeyPressed => target.KeyPressed;

        public string TypedText => target.TypedText;

        protected override void Load()
        {
            base.Load();

            Host.Audio.Mixer.CreateBus("SfxCustom", Host.Audio.Mixer.Samples);
            Host.Logger.LogInformation("DevTools probe loaded");

            Root.Add(target);
            Root.Add(new Box
            {
                Position = new Vector2(10f, 20f),
                Size = new Vector2(120f, 80f),
            });
        }

        protected override void Update()
        {
            base.Update();
            frame++;

            if (frame == 1)
            {
                FirstTree = session.GetSceneTreeAsync().GetAwaiter().GetResult();
                DepthZeroTree = session.GetSceneTreeAsync(maxDepth: 0).GetAwaiter().GetResult();
                BoxMatches = session.FindDrawablesAsync(typeNameContains: nameof(Box)).GetAwaiter().GetResult();

                if (BoxMatches.Count > 0)
                    InspectedBox = session.InspectDrawableAsync(BoxMatches[0].Id).GetAwaiter().GetResult();

                AudioState = session.GetAudioState();
                ScreenshotBytes = session.CaptureScreenshotPngAsync().GetAwaiter().GetResult();

                session.SendMouseClick(new Vector2(20f, 20f));
            }
            else if (frame == 2)
            {
                SecondTree = session.GetSceneTreeAsync().GetAwaiter().GetResult();
                FrameStats = session.GetFrameStats();
                session.SendKey(Key.K, isDown: true);
                session.SendKey(Key.K, isDown: false);
                session.SendTextInput("ok");
            }
        }
    }

    private sealed class InteractiveTarget : Drawable
    {
        public InteractiveTarget()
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
            if (e.Key == Key.K)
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
