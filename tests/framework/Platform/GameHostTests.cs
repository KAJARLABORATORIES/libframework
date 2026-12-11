using System.Collections.Concurrent;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Graphics.Rendering;
using kajarlabs.Framework.IO;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Tests.TestUtilities;
using Microsoft.Extensions.Logging;
using SDL3;

namespace kajarlabs.Framework.Tests.Platform;

public sealed partial class GameHostTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"kajarlabs-host-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
            Directory.Delete(tempDir, true);
    }

    [Fact]
    public void HostCreatesStorageAndFileLogsUsingUserDataPathOverride()
    {
        var overridePath = Path.Combine(tempDir, "custom-user-data");
        var backend = new FakePlatformBackend();

        using var host = new GameHost(new HostOptions
        {
            Organization = "Acme",
            Application = "TestGame",
            UserDataPath = overridePath,
            EnableConsoleLogging = false,
            EnableFileLogging = true,
        }, backend);

        Assert.IsType<FileSystemStorage>(host.Storage);
        Assert.Equal(Path.GetFullPath(overridePath), host.Storage.GetFullPath(""));
        Assert.True(Directory.Exists(overridePath));

        host.Run(new ImmediateExitGame());

        var logsStorage = host.Storage.GetStorageForDirectory("logs");
        var logFiles = logsStorage.GetFiles("").ToList();
        var logFile = Assert.Single(logFiles);

        var logContent = readAllTextShared(logsStorage.GetFullPath(logFile));
        Assert.Contains("Starting GameHost for Acme/TestGame", logContent);
        Assert.Contains("GameHost stopped", logContent);
    }

    [Fact]
    public void InstallsLogRouterBeforeInitializingVideoAndShutsDownInReverseOrder()
    {
        var backend = new FakePlatformBackend
        {
            OnInitializeVideo = router => router?.EmitLog("SDL.Video", LogLevel.Information, "dummy sdl init log"),
        };

        using var host = new GameHost(createTestOptions(), backend);
        using var provider = new CapturingLoggerProvider();
        host.LoggerFactory.AddProvider(provider);

        host.Run(new ImmediateExitGame());

        Assert.Equal(
            [
                "InstallLogRouter",
                "InitializeVideo",
                "CreateWindow",
                "DestroyWindow",
                "ShutdownVideo",
                "DisposeLogRouter",
            ],
            backend.LifecycleCalls);

        Assert.Contains(
            provider.Entries,
            e => e.Category == "SDL.Video" && e.Level == LogLevel.Information && e.Message == "dummy sdl init log");
    }

    [Fact]
    public void WindowCreationEventPumpingAndDestructionRunOnMainInputThread()
    {
        var callerThreadId = Environment.CurrentManagedThreadId;
        var backend = new FakePlatformBackend();
        var game = new RecordingGame(exitAfterUpdates: 3, canExit: () => !backend.PollEventThreadIds.IsEmpty);

        using var host = new GameHost(createTestOptions(), backend);
        host.Run(game);

        Assert.Equal(callerThreadId, backend.CreateWindowThreadId);
        Assert.Equal(callerThreadId, backend.DestroyWindowThreadId);
        Assert.NotEmpty(backend.PollEventThreadIds);
        Assert.All(backend.PollEventThreadIds, id => Assert.Equal(callerThreadId, id));

        Assert.NotEqual(callerThreadId, game.UpdateThreadId);
        Assert.NotEqual(callerThreadId, game.DrawThreadId);
        Assert.NotEqual(game.UpdateThreadId, game.DrawThreadId);

        Assert.True(game.Loaded);
        Assert.True(game.ExitingCalled);
        Assert.True(game.UpdateCount >= 3);
        Assert.False(host.IsRunning);
        Assert.False(host.Window!.IsCreated);
    }

    [Fact]
    public void GameReceivesHostStorageAndLogger()
    {
        var backend = new FakePlatformBackend();
        var game = new LoggingProbeGame();

        using var host = new GameHost(createTestOptions(), backend);
        using var provider = new CapturingLoggerProvider();
        host.LoggerFactory.AddProvider(provider);

        host.Run(game);

        Assert.Same(host, game.Host);
        Assert.Same(host.Storage, game.Storage);
        Assert.Same(host.LoggerFactory, game.LoggerFactory);
        Assert.True(game.Storage.Exists("probe.txt"));
        Assert.Contains(provider.Entries, e => e.Message == "hello from game");
    }

    [Fact]
    public void WindowCloseRequestedEventStopsHostAndRaisesWindowEvent()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);

        var closeEventCount = 0;
        var windowConfigured = false;
        var game = new CallbackGame(onLoad: g =>
        {
            g.Window!.CloseRequested += () => Interlocked.Increment(ref closeEventCount);
            windowConfigured = true;
            backend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowCloseRequested, backend.CreatedWindowId));
        });

        host.Run(game);

        Assert.True(windowConfigured);
        Assert.Equal(1, closeEventCount);
        Assert.False(host.IsRunning);
    }

    [Fact]
    public void QuitEventStopsHostCleanly()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);

        var game = new CallbackGame(onLoad: _ =>
            backend.EnqueueEvent(new PlatformEvent(PlatformEventType.Quit)));

        host.Run(game);

        Assert.False(host.IsRunning);
    }

    [Fact]
    public void WindowResizedEventUpdatesDimensionsAndIgnoresForeignWindowIds()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);

        var resizedEvents = new List<(int Width, int Height)>();
        var game = new CallbackGame(onLoad: g =>
        {
            g.Window!.Resized += (w, h) => resizedEvents.Add((w, h));
            backend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowResized, backend.CreatedWindowId + 999, 100, 100));
            backend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowResized, backend.CreatedWindowId, 1920, 1080));
            backend.EnqueueEvent(new PlatformEvent(PlatformEventType.Quit));
        });

        host.Run(game);

        Assert.Equal([(1920, 1080)], resizedEvents);
        Assert.Equal(1920, host.Window!.Width);
        Assert.Equal(1080, host.Window.Height);
    }

    [Fact]
    public void WindowMutationsFromOtherThreadAreMarshaledToInputThread()
    {
        var callerThreadId = Environment.CurrentManagedThreadId;
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);

        var game = new CallbackGame(
            onLoad: g =>
            {
                g.Window!.Title = "Updated Title";
                g.Window.SetSize(800, 600);
            },
            onUpdate: g =>
            {
                if (!backend.TitleUpdates.IsEmpty && !backend.SizeUpdates.IsEmpty)
                    g.Exit();
            });

        host.Run(game);

        var (actualTitle, titleThreadId) = Assert.Single(backend.TitleUpdates);
        var (actualWidth, actualHeight, sizeThreadId) = Assert.Single(backend.SizeUpdates);

        Assert.Equal("Updated Title", actualTitle);
        Assert.Equal(callerThreadId, titleThreadId);
        Assert.Equal((800, 600), (actualWidth, actualHeight));
        Assert.Equal(callerThreadId, sizeThreadId);
    }

    [Fact]
    public async Task ExitFromExternalThreadIsIdempotentAndStopsHost()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);
        using var started = new ManualResetEventSlim(false);

        var game = new CallbackGame(onLoad: _ => started.Set());

        var runTask = Task.Run(() => host.Run(game), TestContext.Current.CancellationToken);

        Assert.True(started.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        host.Exit();
        host.Exit();

        await runTask;

        Assert.False(host.IsRunning);
        Assert.Equal(["InstallLogRouter", "InitializeVideo", "CreateWindow", "DestroyWindow", "ShutdownVideo", "DisposeLogRouter"], backend.LifecycleCalls);
    }

    [Fact]
    public void CreateWindowFailureRollsBackVideoAndLogRouter()
    {
        var backend = new FakePlatformBackend { ThrowOnCreateWindow = true };
        using var host = new GameHost(createTestOptions(), backend);

        Assert.Throws<InvalidOperationException>(() => host.Run());

        Assert.False(host.IsRunning);
        Assert.Equal(["InstallLogRouter", "InitializeVideo", "ShutdownVideo", "DisposeLogRouter"], backend.LifecycleCalls);
    }

    [Fact]
    public void UnhandledExceptionOnUpdateThreadCleansUpAndPropagates()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);

        var game = new CallbackGame(onUpdate: _ => throw new InvalidOperationException("boom"));

        var ex = Assert.Throws<InvalidOperationException>(() => host.Run(game));

        Assert.Equal("boom", ex.Message);
        Assert.False(host.IsRunning);
        Assert.Equal(["InstallLogRouter", "InitializeVideo", "CreateWindow", "DestroyWindow", "ShutdownVideo", "DisposeLogRouter"], backend.LifecycleCalls);
    }

    [Fact]
    public void PublicApiDoesNotExposeAnySdlTypes()
    {
        var sdlAssembly = typeof(SDL).Assembly;
        var frameworkAssembly = typeof(GameHost).Assembly;

        foreach (var type in frameworkAssembly.GetExportedTypes())
        {
            if (type.Namespace is not (
                "kajarlabs.Framework"
                or "kajarlabs.Framework.Platform"
                or "kajarlabs.Framework.Graphics"
                or "kajarlabs.Framework.Graphics.Rendering"))
            {
                continue;
            }

            foreach (var prop in type.GetProperties())
                Assert.NotSame(sdlAssembly, prop.PropertyType.Assembly);

            foreach (var method in type.GetMethods())
            {
                Assert.NotSame(sdlAssembly, method.ReturnType.Assembly);

                foreach (var param in method.GetParameters())
                    Assert.NotSame(sdlAssembly, param.ParameterType.Assembly);
            }

            foreach (var ctor in type.GetConstructors())
            {
                foreach (var param in ctor.GetParameters())
                    Assert.NotSame(sdlAssembly, param.ParameterType.Assembly);
            }
        }
    }

    [Fact]
    public void WindowedHostInitializesGpuRendererPresentsAndShutsDownBeforeDestroyWindow()
    {
        var mainThreadId = Environment.CurrentManagedThreadId;
        var eventsLog = new ConcurrentQueue<string>();
        var platformBackend = new FakePlatformBackend(eventsLog);
        var gpuBackend = new FakeGpuBackend(eventsLog)
        {
            PixelWidth = 1280,
            PixelHeight = 720,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var game = new GpuProbeGame(
            onDraw: g => g.Renderer.Clear(Color4.MAGENTA),
            shouldExit: () => gpuBackend.BlitCount >= 1);

        host.Run(game);

        Assert.Same(host.Renderer, game.ObservedRenderer);
        Assert.IsType<SdlGpuRenderer>(host.Renderer);
        Assert.Equal(Color4.MAGENTA, gpuBackend.LastClearColor);
        Assert.True(gpuBackend.BlitCount >= 1);
        Assert.Equal(mainThreadId, gpuBackend.CreateDeviceThreadId);
        Assert.Equal(mainThreadId, gpuBackend.ClaimWindowThreadId);
        Assert.Equal(mainThreadId, gpuBackend.ShutdownThreadId);
        Assert.All(gpuBackend.PresentThreadIds, id => Assert.Equal(mainThreadId, id));
        Assert.All(gpuBackend.ClearThreadIds, id => Assert.NotEqual(mainThreadId, id));

        var orderedEvents = eventsLog.ToArray();
        var createWindowIdx = Array.IndexOf(orderedEvents, "CreateWindow");
        var createDeviceIdx = Array.IndexOf(orderedEvents, "CreateDevice");
        var claimWindowIdx = Array.IndexOf(orderedEvents, "ClaimWindow");
        var waitIdleIdx = Array.IndexOf(orderedEvents, "WaitForIdle");
        var releaseWindowIdx = Array.IndexOf(orderedEvents, "ReleaseWindow");
        var destroyDeviceIdx = Array.IndexOf(orderedEvents, "DestroyDevice");
        var destroyWindowIdx = Array.IndexOf(orderedEvents, "DestroyWindow");

        Assert.True(createWindowIdx >= 0);
        Assert.True(createDeviceIdx > createWindowIdx);
        Assert.True(claimWindowIdx > createDeviceIdx);
        Assert.True(waitIdleIdx > claimWindowIdx);
        Assert.True(releaseWindowIdx > waitIdleIdx);
        Assert.True(destroyDeviceIdx > releaseWindowIdx);
        Assert.True(destroyWindowIdx > destroyDeviceIdx);
    }

    [Fact]
    public void WindowResizePropagatesToGpuRendererWithoutDeadlockOnExit()
    {
        var platformBackend = new FakePlatformBackend();
        var gpuBackend = new FakeGpuBackend
        {
            PixelWidth = 1280,
            PixelHeight = 720,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var resizeQueued = false;
        var exitRequested = false;

        var game = new CallbackGame(
            onUpdate: g =>
            {
                if (!resizeQueued)
                {
                    resizeQueued = true;
                    gpuBackend.PixelWidth = 1920;
                    gpuBackend.PixelHeight = 1080;
                    platformBackend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowResized, platformBackend.CreatedWindowId, 1920, 1080));
                    platformBackend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowPixelSizeChanged, platformBackend.CreatedWindowId, 1920, 1080));
                }
                else if (!exitRequested && gpuBackend.LastBlitSourceWidth == 1920 && gpuBackend.LastBlitSourceHeight == 1080)
                {
                    exitRequested = true;
                    platformBackend.EnqueueEvent(new PlatformEvent(PlatformEventType.WindowResized, platformBackend.CreatedWindowId, 800, 600));
                    g.Exit();
                }
            });

        host.Run(game);

        Assert.False(host.IsRunning);
        Assert.Equal(1920u, gpuBackend.LastBlitSourceWidth);
        Assert.Equal(1080u, gpuBackend.LastBlitSourceHeight);
    }

    [Fact]
    public void DrawExceptionCancelsGpuCommandBufferAndCleansUpHost()
    {
        var eventsLog = new ConcurrentQueue<string>();
        var platformBackend = new FakePlatformBackend(eventsLog);
        var gpuBackend = new FakeGpuBackend(eventsLog)
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var game = new ThrowingDrawGame();

        var ex = Assert.Throws<InvalidOperationException>(() => host.Run(game));

        Assert.Equal("draw-boom", ex.Message);
        Assert.False(host.IsRunning);
        Assert.Equal(1, gpuBackend.CancelCount);

        var orderedEvents = eventsLog.ToArray();
        Assert.Contains("DestroyDevice", orderedEvents);
        Assert.Contains("DestroyWindow", orderedEvents);
        Assert.True(Array.IndexOf(orderedEvents, "DestroyWindow") > Array.IndexOf(orderedEvents, "DestroyDevice"));
    }

    [Fact]
    public void WindowedHostCachesNonNullGameWindowInRootDependencies()
    {
        var backend = new FakePlatformBackend();
        using var host = new GameHost(createTestOptions(), backend);
        using var game = new WindowDependencyProbeGame();

        host.Run(game);

        Assert.NotNull(host.Window);
        Assert.Same(host.Window, game.ResolvedWindow);
        Assert.Same(host.Window, game.Child.ResolvedWindow);
        Assert.Same(host, game.Child.ResolvedHost);
        Assert.Same(game, game.Child.ResolvedGame);
    }

    [Fact]
    public void EventWatchRegistersAfterRendererInitAndUnregistersBeforeShutdown()
    {
        var eventsLog = new ConcurrentQueue<string>();
        var platformBackend = new FakePlatformBackend(eventsLog);
        var gpuBackend = new FakeGpuBackend(eventsLog)
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        host.Run(new ImmediateExitGame());

        var ordered = eventsLog.ToArray();
        var createWindowIdx = Array.IndexOf(ordered, "CreateWindow");
        var claimWindowIdx = Array.IndexOf(ordered, "ClaimWindow");
        var addWatchIdx = Array.IndexOf(ordered, "AddEventWatch");
        var removeWatchIdx = Array.IndexOf(ordered, "RemoveEventWatch");
        var waitForIdleIdx = Array.IndexOf(ordered, "WaitForIdle");
        var destroyDeviceIdx = Array.IndexOf(ordered, "DestroyDevice");
        var destroyWindowIdx = Array.IndexOf(ordered, "DestroyWindow");

        Assert.True(createWindowIdx >= 0);
        Assert.True(claimWindowIdx > createWindowIdx);
        Assert.True(addWatchIdx > claimWindowIdx);
        Assert.True(removeWatchIdx > addWatchIdx);
        Assert.True(waitForIdleIdx > removeWatchIdx);
        Assert.True(destroyDeviceIdx > waitForIdleIdx);
        Assert.True(destroyWindowIdx > destroyDeviceIdx);
    }

    [Fact]
    public void ModalResizeAndExposeWatchPresentsLiveFramesWhilePollEventIsBlocked()
    {
        var mainThreadId = Environment.CurrentManagedThreadId;
        var platformBackend = new FakePlatformBackend();
        var gpuBackend = new FakeGpuBackend
        {
            PixelWidth = 640,
            PixelHeight = 480,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var modalEntered = false;
        var modalCompleted = false;
        var blitsDuringModal = 0;

        platformBackend.OnPollEvent = watch =>
        {
            if (modalEntered || watch is null || gpuBackend.ClearThreadIds.IsEmpty)
                return false;

            modalEntered = true;
            var blitsBeforeModal = gpuBackend.BlitCount;

            // Simulate OS modal resize + expose loop synchronously on InputThread without returning from PollEvent.
            gpuBackend.PixelWidth = 1024;
            gpuBackend.PixelHeight = 768;
            var resizeEvent = new PlatformEvent(PlatformEventType.WindowPixelSizeChanged, platformBackend.CreatedWindowId, 1024, 768);
            watch(in resizeEvent);

            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

            while (DateTime.UtcNow < deadline)
            {
                var exposeEvent = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId, Data1: 1);
                watch(in exposeEvent);

                if (gpuBackend.LastBlitSourceWidth == 1024 && gpuBackend.LastBlitSourceHeight == 768)
                {
                    blitsDuringModal = gpuBackend.BlitCount - blitsBeforeModal;
                    modalCompleted = true;
                    break;
                }

                Thread.Sleep(1);
            }

            host.Exit();
            return false;
        };

        var game = new CallbackGame();
        host.Run(game);

        Assert.True(modalEntered);
        Assert.True(modalCompleted);
        Assert.True(blitsDuringModal >= 1);
        Assert.Equal(1024u, gpuBackend.LastBlitSourceWidth);
        Assert.Equal(768u, gpuBackend.LastBlitSourceHeight);
        Assert.Equal(new Viewport(1024, 768), host.Renderer.Viewport);
        Assert.NotEmpty(gpuBackend.PresentThreadIds);
        Assert.All(gpuBackend.PresentThreadIds, id => Assert.Equal(mainThreadId, id));
    }

    [Fact]
    public void EventWatchIgnoresForeignWindowIdsAndOffThreadCallbacks()
    {
        var mainThreadId = Environment.CurrentManagedThreadId;
        var platformBackend = new FakePlatformBackend();
        var gpuBackend = new FakeGpuBackend
        {
            PixelWidth = 640,
            PixelHeight = 480,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var checkedWatch = false;
        var blitsObservedAfterInvalidWatch = 0;
        var offThreadId = mainThreadId;

        platformBackend.OnPollEvent = watch =>
        {
            if (checkedWatch || watch is null || gpuBackend.ClearThreadIds.IsEmpty)
                return false;

            checkedWatch = true;
            var blitsBefore = gpuBackend.BlitCount;

            // Foreign window ID on InputThread must be ignored.
            var foreignResize = new PlatformEvent(PlatformEventType.WindowPixelSizeChanged, platformBackend.CreatedWindowId + 999, 1920, 1080);
            var foreignExpose = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId + 999, Data1: 1);
            watch(in foreignResize);
            watch(in foreignExpose);

            // Matching window ID invoked from a dedicated non-InputThread must be ignored.
            var offThreadResize = new PlatformEvent(PlatformEventType.WindowPixelSizeChanged, platformBackend.CreatedWindowId, 1920, 1080);
            var offThreadExpose = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId, Data1: 1);
            var offThread = new Thread(() =>
            {
                offThreadId = Environment.CurrentManagedThreadId;
                watch(in offThreadResize);
                watch(in offThreadExpose);
            })
            {
                IsBackground = true,
            };
            offThread.Start();
            Assert.True(offThread.Join(TimeSpan.FromSeconds(5)));

            blitsObservedAfterInvalidWatch = gpuBackend.BlitCount - blitsBefore;
            host.Exit();
            return false;
        };

        host.Run(new CallbackGame());

        Assert.True(checkedWatch);
        Assert.NotEqual(mainThreadId, offThreadId);
        Assert.Equal(0, blitsObservedAfterInvalidWatch);
        Assert.Equal(new Viewport(640, 480), host.Renderer.Viewport);
    }

    [Fact]
    public void ReentrantEventWatchDuringPresentIsIgnoredWithoutDeadlock()
    {
        var platformBackend = new FakePlatformBackend();
        var gpuBackend = new FakeGpuBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var reentrantAttempted = false;
        var watchTriggered = false;

        gpuBackend.OnBlitTexture = () =>
        {
            if (!watchTriggered || reentrantAttempted)
                return;

            reentrantAttempted = true;
            var nestedResize = new PlatformEvent(PlatformEventType.WindowPixelSizeChanged, platformBackend.CreatedWindowId, 320, 240);
            var nestedExpose = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId, Data1: 1);
            platformBackend.EmitWatchEvent(in nestedResize);
            platformBackend.EmitWatchEvent(in nestedExpose);
        };

        platformBackend.OnPollEvent = watch =>
        {
            if (watchTriggered || watch is null || gpuBackend.ClearThreadIds.IsEmpty)
                return false;

            watchTriggered = true;
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

            while (!reentrantAttempted && DateTime.UtcNow < deadline)
            {
                var expose = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId, Data1: 1);
                watch(in expose);
                Thread.Sleep(1);
            }

            host.Exit();
            return false;
        };

        host.Run(new CallbackGame());

        Assert.True(reentrantAttempted);
        Assert.Equal(new Viewport(800, 600), host.Renderer.Viewport);
    }

    [Fact]
    public void ExceptionInEventWatchDoesNotEscapeCallbackAndStopsHostCleanly()
    {
        var platformBackend = new FakePlatformBackend();
        var gpuBackend = new FakeGpuBackend
        {
            PixelWidth = 800,
            PixelHeight = 600,
        };

        using var host = new GameHost(createTestOptions(), platformBackend, gpuBackend);
        var callbackThrew = false;
        var triggered = false;
        var shouldThrowOnBlit = false;

        gpuBackend.OnBlitTexture = () =>
        {
            if (shouldThrowOnBlit)
                throw new InvalidOperationException("watch-present-boom");
        };

        platformBackend.OnPollEvent = watch =>
        {
            if (triggered || watch is null || gpuBackend.ClearThreadIds.IsEmpty)
                return false;

            triggered = true;
            shouldThrowOnBlit = true;

            try
            {
                var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

                while (!host.IsExitRequested && DateTime.UtcNow < deadline)
                {
                    var expose = new PlatformEvent(PlatformEventType.WindowExposed, platformBackend.CreatedWindowId, Data1: 1);
                    watch(in expose);
                    Thread.Sleep(1);
                }
            }
            catch
            {
                callbackThrew = true;
            }

            return false;
        };

        var ex = Assert.Throws<InvalidOperationException>(() => host.Run(new CallbackGame()));

        Assert.False(callbackThrew);
        Assert.Equal("watch-present-boom", ex.Message);
        Assert.False(host.IsRunning);
    }

    private static string readAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private HostOptions createTestOptions() => new()
    {
        Organization = "kajarlabs",
        Application = "HostTests",
        UserDataPath = tempDir,
        EnableConsoleLogging = false,
        EnableFileLogging = true,
    };

    private sealed class ImmediateExitGame : Game
    {
        protected override void Load() => Exit();
    }

    private sealed partial class WindowDependencyProbeGame : Game
    {
        [Resolved]
        public GameWindow ResolvedWindow { get; private set; } = null!;

        public WindowConsumerDrawable Child { get; } = new();

        protected override void Load()
        {
            Root.Add(Child);
            Exit();
        }
    }

    private sealed partial class WindowConsumerDrawable : Drawable
    {
        [Resolved]
        public Game ResolvedGame { get; private set; } = null!;

        [Resolved]
        public GameHost ResolvedHost { get; private set; } = null!;

        [Resolved]
        public GameWindow ResolvedWindow { get; private set; } = null!;
    }

    private sealed class RecordingGame(int exitAfterUpdates, Func<bool>? canExit = null) : Game
    {
        private int drawThreadId;

        public bool Loaded { get; private set; }
        public bool ExitingCalled { get; private set; }
        public int UpdateThreadId { get; private set; }
        public int DrawThreadId => Volatile.Read(ref drawThreadId);
        public int UpdateCount { get; private set; }

        protected override void Load() => Loaded = true;

        protected override void Update()
        {
            UpdateThreadId = Environment.CurrentManagedThreadId;
            UpdateCount++;

            if (UpdateCount >= exitAfterUpdates && DrawThreadId != 0 && (canExit is null || canExit()))
                Exit();
        }

        protected override void Draw() => Volatile.Write(ref drawThreadId, Environment.CurrentManagedThreadId);

        protected override void Exiting() => ExitingCalled = true;
    }

    private sealed class LoggingProbeGame : Game
    {
        protected override void Load()
        {
            using (var stream = Storage.GetStream("probe.txt", FileAccess.Write, FileMode.Create))
            {
                stream.Write("ok"u8);
            }

            Logger.LogInformation("hello from game");
            Exit();
        }
    }

    private sealed class CallbackGame : Game
    {
        private readonly Action<Game>? onLoad;
        private readonly Action<Game>? onUpdate;

        public CallbackGame(Action<Game>? onLoad = null, Action<Game>? onUpdate = null)
        {
            this.onLoad = onLoad;
            this.onUpdate = onUpdate;
        }

        protected override void Load() => onLoad?.Invoke(this);

        protected override void Update() => onUpdate?.Invoke(this);
    }

    private sealed class GpuProbeGame : Game
    {
        private readonly Action<Game> onDraw;
        private readonly Func<bool> shouldExit;

        public GpuProbeGame(Action<Game> onDraw, Func<bool> shouldExit)
        {
            this.onDraw = onDraw;
            this.shouldExit = shouldExit;
        }

        public IRenderer? ObservedRenderer { get; private set; }

        protected override void Load() => ObservedRenderer = Renderer;

        protected override void Update()
        {
            if (shouldExit())
                Exit();
        }

        protected override void Draw() => onDraw(this);
    }

    private sealed class ThrowingDrawGame : Game
    {
        protected override void Draw()
        {
            Renderer.Clear(Color4.RED);
            throw new InvalidOperationException("draw-boom");
        }
    }

    private sealed class FakePlatformBackend : IPlatformBackend
    {
        private readonly ConcurrentQueue<PlatformEvent> events = new();
        private readonly ConcurrentQueue<string>? sharedEvents;
        private FakeLogRouter? activeRouter;
        private PlatformEventWatchCallback? activeEventWatch;

        public FakePlatformBackend(ConcurrentQueue<string>? sharedEvents = null)
        {
            this.sharedEvents = sharedEvents;
        }

        public List<string> LifecycleCalls { get; } = [];
        public ConcurrentQueue<int> PollEventThreadIds { get; } = new();
        public ConcurrentQueue<(string Title, int ThreadId)> TitleUpdates { get; } = new();
        public ConcurrentQueue<(int Width, int Height, int ThreadId)> SizeUpdates { get; } = new();

        public int CreateWindowThreadId { get; private set; }
        public int DestroyWindowThreadId { get; private set; }
        public uint CreatedWindowId { get; private set; } = 42;
        public bool ThrowOnCreateWindow { get; set; }
        public Action<FakeLogRouter?>? OnInitializeVideo { get; set; }
        public Func<PlatformEventWatchCallback?, bool>? OnPollEvent { get; set; }

        public void EnqueueEvent(PlatformEvent platformEvent) => events.Enqueue(platformEvent);

        public void EmitWatchEvent(in PlatformEvent platformEvent)
            => Volatile.Read(ref activeEventWatch)?.Invoke(in platformEvent);

        public IDisposable InstallLogRouter(ILoggerFactory loggerFactory)
        {
            LifecycleCalls.Add("InstallLogRouter");
            activeRouter = new FakeLogRouter(loggerFactory);
            return new LogRouterToken(this);
        }

        public IDisposable InitializeVideo(string? videoDriverHint = null)
        {
            LifecycleCalls.Add("InitializeVideo");
            OnInitializeVideo?.Invoke(activeRouter);
            return new VideoToken(this);
        }

        public bool IsDummyVideoDriver() => false;

        public nint CreateWindow(string title, int width, int height, bool resizable)
        {
            CreateWindowThreadId = Environment.CurrentManagedThreadId;

            if (ThrowOnCreateWindow)
                throw new InvalidOperationException("Simulated CreateWindow failure.");

            LifecycleCalls.Add("CreateWindow");
            sharedEvents?.Enqueue("CreateWindow");
            return new nint(100);
        }

        public void DestroyWindow(nint handle)
        {
            DestroyWindowThreadId = Environment.CurrentManagedThreadId;
            LifecycleCalls.Add("DestroyWindow");
            sharedEvents?.Enqueue("DestroyWindow");
        }

        public uint GetWindowId(nint handle) => CreatedWindowId;

        public void SetWindowTitle(nint handle, string title)
            => TitleUpdates.Enqueue((title, Environment.CurrentManagedThreadId));

        public void GetWindowSize(nint handle, out int width, out int height)
        {
            width = 1280;
            height = 720;
        }

        public bool GetWindowPixelSize(nint handle, out int width, out int height)
        {
            width = 1280;
            height = 720;
            return true;
        }

        public void SetWindowSize(nint handle, int width, int height)
            => SizeUpdates.Enqueue((width, height, Environment.CurrentManagedThreadId));

        public void StartTextInput(nint handle)
        {
        }

        public void StopTextInput(nint handle)
        {
        }

        public void SetTextInputArea(nint handle, RectangleI? area, int cursorOffset)
        {
        }

        public string? GetClipboardText() => null;

        public void SetClipboardText(string text)
        {
        }

        public bool PollEvent(out PlatformEvent platformEvent)
        {
            PollEventThreadIds.Enqueue(Environment.CurrentManagedThreadId);

            if (OnPollEvent is { } hook && hook(Volatile.Read(ref activeEventWatch)))
            {
                platformEvent = default;
                return false;
            }

            return events.TryDequeue(out platformEvent);
        }

        public IDisposable AddEventWatch(PlatformEventWatchCallback callback)
        {
            Volatile.Write(ref activeEventWatch, callback);
            sharedEvents?.Enqueue("AddEventWatch");
            return new EventWatchToken(this, callback);
        }

        public sealed class FakeLogRouter(ILoggerFactory loggerFactory)
        {
            public void EmitLog(string category, LogLevel level, string message)
                => loggerFactory.CreateLogger(category).Log(level, "{Message}", message);
        }

        private sealed class LogRouterToken(FakePlatformBackend owner) : IDisposable
        {
            public void Dispose()
            {
                owner.activeRouter = null;
                owner.LifecycleCalls.Add("DisposeLogRouter");
            }
        }

        private sealed class EventWatchToken : IDisposable
        {
            private readonly FakePlatformBackend owner;
            private readonly PlatformEventWatchCallback callback;
            private int disposed;

            public EventWatchToken(FakePlatformBackend owner, PlatformEventWatchCallback callback)
            {
                this.owner = owner;
                this.callback = callback;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref disposed, 1) != 0)
                    return;

                Interlocked.CompareExchange(ref owner.activeEventWatch, null, callback);
                owner.sharedEvents?.Enqueue("RemoveEventWatch");
            }
        }

        private sealed class VideoToken(FakePlatformBackend owner) : IDisposable
        {
            public void Dispose() => owner.LifecycleCalls.Add("ShutdownVideo");
        }
    }

    private sealed class FakeGpuBackend : StubGpuBackend
    {
        private readonly Lock sync = new();
        private readonly ConcurrentQueue<string>? sharedEvents;

        public FakeGpuBackend(ConcurrentQueue<string>? sharedEvents = null)
        {
            this.sharedEvents = sharedEvents;
        }

        public int CreateDeviceThreadId { get; private set; }
        public int ClaimWindowThreadId { get; private set; }
        public int ShutdownThreadId { get; private set; }
        public int BlitCount { get; private set; }
        public int CancelCount { get; private set; }
        public uint LastBlitSourceWidth { get; private set; }
        public uint LastBlitSourceHeight { get; private set; }
        public Color4 LastClearColor { get; private set; }
        public Action? OnBlitTexture { get; set; }
        public ConcurrentQueue<int> PresentThreadIds { get; } = new();
        public ConcurrentQueue<int> ClearThreadIds { get; } = new();

        public override nint CreateDevice(GpuShaderFormats shaderFormats, bool debugMode, string? preferredDriver)
        {
            CreateDeviceThreadId = Environment.CurrentManagedThreadId;
            sharedEvents?.Enqueue("CreateDevice");
            return NextHandle();
        }

        public override void DestroyDevice(nint device)
        {
            ShutdownThreadId = Environment.CurrentManagedThreadId;
            sharedEvents?.Enqueue("DestroyDevice");
        }

        public override bool ClaimWindow(nint device, nint windowHandle)
        {
            ClaimWindowThreadId = Environment.CurrentManagedThreadId;
            sharedEvents?.Enqueue("ClaimWindow");
            return true;
        }

        public override void ReleaseWindow(nint device, nint windowHandle) => sharedEvents?.Enqueue("ReleaseWindow");
        public override void ReleaseTexture(nint device, nint texture) => sharedEvents?.Enqueue("ReleaseTexture");
        public override void ReleaseSampler(nint device, nint sampler) => sharedEvents?.Enqueue("ReleaseSampler");
        public override void ReleaseShader(nint device, nint shader) => sharedEvents?.Enqueue("ReleaseShader");
        public override void ReleaseGraphicsPipeline(nint device, nint pipeline) => sharedEvents?.Enqueue("ReleaseGraphicsPipeline");

        public override bool CancelCommandBuffer(nint commandBuffer)
        {
            lock (sync)
                CancelCount++;
            return true;
        }

        public override void ClearColorTarget(nint commandBuffer, nint colorTargetTexture, Color4 clearColor)
        {
            ClearThreadIds.Enqueue(Environment.CurrentManagedThreadId);
            lock (sync)
                LastClearColor = clearColor;
        }

        public override void BlitTexture(nint commandBuffer, nint sourceTexture, uint sourceWidth, uint sourceHeight, nint destinationTexture, uint destinationWidth, uint destinationHeight)
        {
            PresentThreadIds.Enqueue(Environment.CurrentManagedThreadId);
            lock (sync)
            {
                BlitCount++;
                LastBlitSourceWidth = sourceWidth;
                LastBlitSourceHeight = sourceHeight;
            }

            OnBlitTexture?.Invoke();
        }

        public override bool WaitForIdle(nint device)
        {
            sharedEvents?.Enqueue("WaitForIdle");
            return true;
        }
    }
}
