using System.Diagnostics;
using System.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Executes a single <see cref="TestScene"/> deterministically on a dedicated <see cref="HeadlessGameHost"/>
/// until all steps complete, a step fails, or the scene timeout is exceeded.
/// </summary>
public static class HeadlessTestSceneRunner
{
    /// <summary>
    /// Executes <typeparamref name="TScene"/> headlessly and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    public static TestSceneRunResult Run<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => Run(static () => new TScene(), typeof(TScene).Name, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> headlessly
    /// and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    public static TestSceneRunResult Run(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return Run(descriptor.Factory, descriptor.FullName, options);
    }

    /// <summary>
    /// Executes the <see cref="TestScene"/> created by <paramref name="factory"/> headlessly
    /// and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    public static TestSceneRunResult Run(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        var result = TryRun(factory, sceneName, options);

        if (!result.Succeeded)
            throw new TestSceneFailureException(result);

        return result;
    }

    /// <summary>
    /// Executes <typeparamref name="TScene"/> headlessly and returns the structured <see cref="TestSceneRunResult"/>
    /// without throwing on scene failure.
    /// </summary>
    public static TestSceneRunResult TryRun<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => TryRun(static () => new TScene(), typeof(TScene).Name, options);

    /// <summary>
    /// Executes the <see cref="TestScene"/> described by <paramref name="descriptor"/> headlessly
    /// and returns the structured <see cref="TestSceneRunResult"/> without throwing on scene failure.
    /// </summary>
    public static TestSceneRunResult TryRun(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return TryRun(descriptor.Factory, descriptor.FullName, options);
    }

    /// <summary>
    /// Executes the <see cref="TestScene"/> created by <paramref name="factory"/> headlessly
    /// and returns the structured <see cref="TestSceneRunResult"/> without throwing on scene failure.
    /// </summary>
    public static TestSceneRunResult TryRun(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var effectiveOptions = options ?? HeadlessTestOptions.DEFAULT;
        effectiveOptions.Validate();

        var resolvedName = string.IsNullOrWhiteSpace(sceneName) ? "TestScene" : sceneName;
        var tempPath = Path.Combine(Path.GetTempPath(), $"kajarlabs-test-{Guid.NewGuid():N}");

        var hostOptions = new HostOptions
        {
            Organization = "kajarlabs",
            Application = "HeadlessTestSceneRunner",
            UserDataPath = tempPath,
            WindowWidth = effectiveOptions.ViewportWidth,
            WindowHeight = effectiveOptions.ViewportHeight,
            EnableConsoleLogging = false,
            EnableFileLogging = false,
        };

        var startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            using var host = new HeadlessGameHost(hostOptions);
            using var game = new RunnerGame(factory, resolvedName, effectiveOptions, startTimestamp);

            try
            {
                host.Run(game);
            }
            catch (Exception ex) when (game.CapturedResult is null)
            {
                return TestSceneRunResult.CreateHostFailure(
                    game.ActiveScene,
                    resolvedName,
                    Stopwatch.GetElapsedTime(startTimestamp),
                    ex);
            }

            if (game.CapturedResult is { } captured)
                return captured;

            return TestSceneRunResult.CreateHostFailure(
                game.ActiveScene,
                resolvedName,
                Stopwatch.GetElapsedTime(startTimestamp),
                new InvalidOperationException("Host exited before TestScene execution completed."));
        }
        finally
        {
            cleanupTempDirectory(tempPath);
        }
    }

    internal static void CleanupTempDirectory(string path) => cleanupTempDirectory(path);

    private static void cleanupTempDirectory(string path)
    {
        if (!Directory.Exists(path))
            return;

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup of temporary test directory.
        }
    }

    private sealed class RunnerGame : Game
    {
        private readonly Func<TestScene> factory;
        private readonly string sceneName;
        private readonly HeadlessTestOptions options;
        private readonly long startTimestamp;

        private Container? viewportHost;

        public RunnerGame(Func<TestScene> factory, string sceneName, HeadlessTestOptions options, long startTimestamp)
        {
            this.factory = factory;
            this.sceneName = sceneName;
            this.options = options;
            this.startTimestamp = startTimestamp;
        }

        public TestScene? ActiveScene { get; private set; }

        public TestSceneRunResult? CapturedResult { get; private set; }

        protected override void Load()
        {
            var scene = factory();
            ActiveScene = scene;
            scene.SceneClock.FixedFrameDeltaMs = options.FrameDeltaMs;

            viewportHost = new Container
            {
                Size = new Vector2(options.ViewportWidth, options.ViewportHeight),
            };
            viewportHost.Add(scene);
            Root.Add(viewportHost);

            scene.Steps.RunAll();
        }

        protected override void Update()
        {
            if (CapturedResult is not null || ActiveScene is not { } scene)
                return;

            var runner = scene.Steps;

            if (runner.State is StepRunnerState.Completed or StepRunnerState.Failed)
            {
                CapturedResult = TestSceneRunResult.FromScene(scene, sceneName, Stopwatch.GetElapsedTime(startTimestamp));
                Exit();
                return;
            }

            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);

            if (elapsed.TotalMilliseconds >= options.SceneTimeoutMs)
            {
                CapturedResult = TestSceneRunResult.CreateTimeout(scene, sceneName, options.SceneTimeoutMs, elapsed);
                Exit();
            }
        }
    }
}
