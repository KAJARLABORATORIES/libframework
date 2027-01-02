using System.Diagnostics;
using System.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Maintains a reusable, serialized <see cref="HeadlessGameHost"/> so sequential <see cref="TestScene"/> runs
/// avoid repeated SDL dummy initialization while guaranteeing strict state isolation and automatic fault recovery.
/// </summary>
public sealed class HeadlessTestHost : IDisposable
{
    private readonly Lock runLock = new();

    private HostSession? session;
    private bool disposed;

    /// <summary>
    /// Executes <typeparamref name="TScene"/> on this reusable headless host and throws
    /// <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => Run(static () => new TScene(), typeof(TScene).Name, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> on this reusable headless host
    /// and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => Run(descriptor, scenario: null, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> and optional
    /// <paramref name="scenario"/> on this reusable headless host and throws
    /// <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return Run(() => descriptor.CreateScene(scenario), descriptor.FormatDisplayName(scenario), options);
    }

    /// <summary>
    /// Executes the <see cref="TestScene"/> created by <paramref name="factory"/> on this reusable headless host
    /// and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        var result = TryRun(factory, sceneName, options);

        if (!result.Succeeded)
            throw new TestSceneFailureException(result);

        return result;
    }

    /// <summary>
    /// Executes <typeparamref name="TScene"/> on this reusable headless host and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => TryRun(static () => new TScene(), typeof(TScene).Name, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> on this reusable headless host
    /// and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => TryRun(descriptor, scenario: null, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> and optional
    /// <paramref name="scenario"/> on this reusable headless host and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return TryRun(() => descriptor.CreateScene(scenario), descriptor.FormatDisplayName(scenario), options);
    }

    /// <summary>
    /// Executes the <see cref="TestScene"/> created by <paramref name="factory"/> on this reusable headless host
    /// and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var effectiveOptions = options ?? HeadlessTestOptions.DEFAULT;
        effectiveOptions.Validate();

        var resolvedName = string.IsNullOrWhiteSpace(sceneName) ? "TestScene" : sceneName;

        lock (runLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            var activeSession = ensureSession();
            return activeSession.Execute(factory, resolvedName, effectiveOptions);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (runLock)
        {
            if (disposed)
                return;

            disposed = true;
            session?.Dispose();
            session = null;
        }
    }

    private HostSession ensureSession()
    {
        if (session is not null && !session.IsFaulted && session.IsAlive)
            return session;

        session?.Dispose();
        session = HostSession.StartNew();
        return session;
    }

    private sealed class HostSession : IDisposable
    {
        private readonly string tempPath;
        private readonly HeadlessGameHost host;
        private readonly PersistentTestGame game;
        private readonly Thread hostThread;

        private bool disposed;

        private HostSession(string tempPath, HeadlessGameHost host, PersistentTestGame game, Thread hostThread)
        {
            this.tempPath = tempPath;
            this.host = host;
            this.game = game;
            this.hostThread = hostThread;
        }

        public bool IsFaulted => game.IsFaulted;

        public bool IsAlive => hostThread.IsAlive;

        public static HostSession StartNew()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-testhost-{Guid.NewGuid():N}");
            var hostOptions = new HostOptions
            {
                Organization = "kajarlabs",
                Application = "HeadlessTestHost",
                UserDataPath = tempPath,
                WindowWidth = 1280,
                WindowHeight = 720,
                EnableConsoleLogging = false,
                EnableFileLogging = false,
            };

            var host = new HeadlessGameHost(hostOptions);
            host.Threads.Input.TargetFrequency = 60;
            host.Threads.Audio.TargetFrequency = 60;
            host.Threads.Draw.TargetFrequency = 60;
            host.Threads.Update.TargetFrequency = 0;

            var game = new PersistentTestGame();

            var thread = new Thread(() =>
            {
                try
                {
                    host.Run(game);
                }
                catch (Exception ex)
                {
                    game.NotifyHostCrashed(ex);
                }
            })
            {
                Name = "kajarlabs.HeadlessTestHost",
                IsBackground = true,
            };

            thread.Start();
            game.WaitUntilLoaded();

            return new HostSession(tempPath, host, game, thread);
        }

        public TestSceneRunResult Execute(Func<TestScene> factory, string sceneName, HeadlessTestOptions options)
        {
            using var request = new SceneRunRequest(factory, sceneName, options);
            game.EnqueueRequest(request);
            request.CompletedSignal.Wait();
            return request.Result!;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            game.RequestShutdown();
            host.Exit();

            if (hostThread.IsAlive)
                hostThread.Join();

            game.Dispose();
            host.Dispose();
            HeadlessTestSceneRunner.CleanupTempDirectory(tempPath);
        }
    }

    private sealed class SceneRunRequest : IDisposable
    {
        public SceneRunRequest(Func<TestScene> factory, string sceneName, HeadlessTestOptions options)
        {
            Factory = factory;
            SceneName = sceneName;
            Options = options;
        }

        public Func<TestScene> Factory { get; }

        public string SceneName { get; }

        public HeadlessTestOptions Options { get; }

        public ManualResetEventSlim CompletedSignal { get; } = new(false);

        public TestSceneRunResult? Result { get; private set; }

        public void Complete(TestSceneRunResult result)
        {
            Result = result;
            CompletedSignal.Set();
        }

        public void Dispose() => CompletedSignal.Dispose();
    }

    private sealed class PersistentTestGame : Game
    {
        private readonly AutoResetEvent workSignal = new(false);
        private readonly ManualResetEvent shutdownSignal = new(false);
        private readonly ManualResetEventSlim loadedSignal = new(false);
        private readonly WaitHandle[] idleWaitHandles;
        private readonly Lock requestLock = new();

        private SceneRunRequest? activeRequest;
        private TestScene? activeScene;
        private Container? viewportHost;
        private long requestStartTimestamp;
        private Exception? startupException;
        private int faulted;

        public PersistentTestGame()
        {
            idleWaitHandles = [workSignal, shutdownSignal];
        }

        public bool IsFaulted => Volatile.Read(ref faulted) != 0;

        public void WaitUntilLoaded()
        {
            loadedSignal.Wait();

            if (startupException is not null)
                throw new InvalidOperationException("Failed to start reusable HeadlessTestHost.", startupException);
        }

        public void EnqueueRequest(SceneRunRequest request)
        {
            lock (requestLock)
                activeRequest = request;

            workSignal.Set();
        }

        public void RequestShutdown()
            => shutdownSignal.Set();

        public void NotifyHostCrashed(Exception ex)
        {
            Volatile.Write(ref faulted, 1);
            startupException ??= ex;
            loadedSignal.Set();

            SceneRunRequest? pending;

            lock (requestLock)
            {
                pending = activeRequest;
                activeRequest = null;
            }

            if (pending is not null)
            {
                var elapsed = requestStartTimestamp != 0
                    ? Stopwatch.GetElapsedTime(requestStartTimestamp)
                    : TimeSpan.Zero;

                pending.Complete(TestSceneRunResult.CreateHostFailure(activeScene, pending.SceneName, elapsed, ex));
            }
        }

        protected override void Load()
        {
            loadedSignal.Set();
        }

        protected override void Update()
        {
            SceneRunRequest? current;

            lock (requestLock)
                current = activeRequest;

            if (current is null)
            {
                if (!shutdownSignal.WaitOne(0))
                    WaitHandle.WaitAny(idleWaitHandles, 50);

                lock (requestLock)
                    current = activeRequest;

                if (current is null)
                    return;
            }

            if (activeScene is null)
            {
                resetHostStateForNewScene();
                requestStartTimestamp = Stopwatch.GetTimestamp();

                var scene = current.Factory();
                scene.SceneClock.FixedFrameDeltaMs = current.Options.FrameDeltaMs;

                viewportHost = new Container
                {
                    Size = new Vector2(current.Options.ViewportWidth, current.Options.ViewportHeight),
                };
                viewportHost.Add(scene);
                Root.Add(viewportHost);

                activeScene = scene;
                scene.Steps.RunAll();
                return;
            }

            var runner = activeScene.Steps;
            var elapsed = Stopwatch.GetElapsedTime(requestStartTimestamp);

            if (runner.State is StepRunnerState.Completed or StepRunnerState.Failed)
            {
                finishCurrentRequest(current, TestSceneRunResult.FromScene(activeScene, current.SceneName, elapsed));
                return;
            }

            if (elapsed.TotalMilliseconds >= current.Options.SceneTimeoutMs)
            {
                finishCurrentRequest(
                    current,
                    TestSceneRunResult.CreateTimeout(activeScene, current.SceneName, current.Options.SceneTimeoutMs, elapsed));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                workSignal.Dispose();
                shutdownSignal.Dispose();
                loadedSignal.Dispose();
            }

            base.Dispose(disposing);
        }

        private void finishCurrentRequest(SceneRunRequest request, TestSceneRunResult result)
        {
            resetHostStateForNewScene();

            lock (requestLock)
            {
                if (ReferenceEquals(activeRequest, request))
                    activeRequest = null;
            }

            activeScene = null;
            viewportHost = null;
            requestStartTimestamp = 0;

            request.Complete(result);
        }

        private void resetHostStateForNewScene()
        {
            Root.Clear(disposeImmediately: true);
            InputManager.ResetInputState();
            Clipboard.SetText(string.Empty);
        }
    }
}
