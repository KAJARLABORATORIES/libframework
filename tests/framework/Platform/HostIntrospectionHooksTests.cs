using System.Collections.Concurrent;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Logging;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using Microsoft.Extensions.Logging;
using Xunit;

namespace kajarlabs.Framework.Tests.Platform;

[Collection("SDL")]
public sealed class HostIntrospectionHooksTests
{
    [Fact]
    public void HostOptions_AdditionalLogSinks_ReceivesMessagesAlongsideDisabledDefaults()
    {
        var sink = new RecordingLogSink();
        var options = new HostOptions
        {
            UserDataPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-hooks-log-{Guid.NewGuid():N}"),
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            MinimumLogLevel = LogLevel.Information,
            AdditionalLogSinks = [sink],
        };

        try
        {
            using var host = new HeadlessGameHost(options);
            var game = new LoggingProbeGame();
            host.RunFrames(game, 2);

            Assert.Contains(sink.Messages, static m => m.Message.Contains("Probe log entry", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(options.UserDataPath))
                Directory.Delete(options.UserDataPath, recursive: true);
        }
    }

    [Fact]
    public void HostOptions_AdditionalLogSinks_ThrowsOnNullElement()
    {
        var options = new HostOptions
        {
            EnableConsoleLogging = false,
            EnableFileLogging = false,
            AdditionalLogSinks = [null!],
        };

        Assert.Throws<ArgumentNullException>(() => new HeadlessGameHost(options));
    }

    [Fact]
    public async Task GameHost_ActiveGame_ThreadWorkDuration_AndCaptureFrameAsync()
    {
        using var host = new HeadlessGameHost();
        var game = new IntrospectionProbeGame();

        Assert.Null(host.ActiveGame);
        Assert.Null(await host.CaptureFrameAsync(TestContext.Current.CancellationToken));

        host.RunFrames(game, 3);

        Assert.Same(game, game.ObservedActiveGame);
        Assert.Null(host.ActiveGame);
        Assert.Null(game.ObservedCaptureResult);
        Assert.True(double.IsFinite(host.Threads.Update.LastWorkDurationMs));
        Assert.True(host.Threads.Update.LastWorkDurationMs >= 0.0);
        Assert.True(host.Threads.Update.FrameCount >= 3);
    }

    [Fact]
    public void GameHost_BaseReference_InjectsSyntheticInputToRunningGame()
    {
        using var headlessHost = new HeadlessGameHost();
        GameHost baseHost = headlessHost;
        var game = new InputProbeGame(baseHost);

        headlessHost.RunFrames(game, 4);

        Assert.True(game.ReceivedMouseMove);
        Assert.True(game.ReceivedKeyDown);
        Assert.Equal("hi", game.ReceivedText);
    }

    private sealed class RecordingLogSink : ILogSink
    {
        public ConcurrentQueue<LogMessage> Messages { get; } = new();

        public void Write(in LogMessage message) => Messages.Enqueue(message);

        public void Flush()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class LoggingProbeGame : Game
    {
        private bool logged;

        protected override void Update()
        {
            base.Update();

            if (!logged)
            {
                logged = true;
                Host.Logger.LogInformation("Probe log entry");
            }
        }
    }

    private sealed class IntrospectionProbeGame : Game
    {
        public Game? ObservedActiveGame { get; private set; }

        public kajarlabs.Framework.Graphics.CapturedFrame? ObservedCaptureResult { get; private set; }

        protected override void Update()
        {
            base.Update();
            ObservedActiveGame = Host.ActiveGame;
            ObservedCaptureResult = Host.CaptureFrameAsync().GetAwaiter().GetResult();
        }
    }

    private sealed class InputProbeGame : Game
    {
        private readonly GameHost targetHost;
        private readonly InputProbeDrawable probe = new();
        private int updateCount;

        public InputProbeGame(GameHost targetHost)
        {
            this.targetHost = targetHost;
        }

        public bool ReceivedMouseMove => probe.ReceivedMouseMove;

        public bool ReceivedKeyDown => probe.ReceivedKeyDown;

        public string ReceivedText => probe.ReceivedText;

        protected override void Load()
        {
            base.Load();
            Root.Add(probe);
        }

        protected override void Update()
        {
            base.Update();
            updateCount++;

            if (updateCount == 1)
            {
                targetHost.InjectWindowFocus(true);
                targetHost.InjectMouseMove(new Vector2(24f, 32f));
                targetHost.InjectMouseDown(MouseButton.Left, new Vector2(24f, 32f));
                targetHost.InjectMouseUp(MouseButton.Left, new Vector2(24f, 32f));
            }
            else if (updateCount == 2)
            {
                targetHost.InjectKeyDown(Key.A);
                targetHost.InjectTextInput("hi");
            }
        }
    }

    private sealed class InputProbeDrawable : Drawable
    {
        public InputProbeDrawable()
        {
            RelativeSizeAxes = Axes.Both;
            Size = Vector2.One;
        }

        public override bool AcceptsFocus => true;

        public bool ReceivedMouseMove { get; private set; }

        public bool ReceivedKeyDown { get; private set; }

        public string ReceivedText { get; private set; } = string.Empty;

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            ReceivedMouseMove = true;
            return true;
        }

        protected override bool OnMouseDown(MouseDownEvent e) => true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.A)
                ReceivedKeyDown = true;

            return true;
        }

        protected override bool OnTextInput(TextInputEvent e)
        {
            ReceivedText += e.Text;
            return true;
        }
    }
}
