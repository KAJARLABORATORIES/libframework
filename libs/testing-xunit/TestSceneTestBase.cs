using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Convenient base class for xUnit v3 test classes executing runner-agnostic <see cref="TestScene"/>s
/// against a shared <see cref="HeadlessTestHostFixture"/>.
/// </summary>
public abstract class TestSceneTestBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneTestBase"/> class.
    /// </summary>
    /// <param name="fixture">The shared headless host fixture injected by xUnit v3.</param>
    /// <param name="output">Optional xUnit output helper for recording scene execution diagnostics.</param>
    protected TestSceneTestBase(HeadlessTestHostFixture fixture, ITestOutputHelper? output = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        HostFixture = fixture;
        Output = output;
    }

    /// <summary>
    /// Gets the shared <see cref="HeadlessTestHostFixture"/> backing this test class.
    /// </summary>
    protected HeadlessTestHostFixture HostFixture { get; }

    /// <summary>
    /// Gets the reusable <see cref="HeadlessTestHost"/> owned by <see cref="HostFixture"/>.
    /// </summary>
    protected HeadlessTestHost Host => HostFixture.Host;

    /// <summary>
    /// Gets the optional xUnit v3 output helper supplied to this test class.
    /// </summary>
    protected ITestOutputHelper? Output { get; }

    /// <summary>
    /// Gets the default <see cref="HeadlessTestOptions"/> applied when a run call omits explicit options.
    /// </summary>
    protected virtual HeadlessTestOptions? DefaultOptions => null;

    /// <summary>
    /// Executes <typeparamref name="TScene"/> headlessly and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    protected TestSceneRunResult RunTestScene<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => executeCore(static () => new TScene(), typeof(TScene).Name, options, throwOnFailure: true);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> headlessly
    /// and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    protected TestSceneRunResult RunTestScene(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => RunTestScene(descriptor, scenario: null, options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> and optional <paramref name="scenario"/>
    /// headlessly and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    protected TestSceneRunResult RunTestScene(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return executeCore(() => descriptor.CreateScene(scenario), descriptor.FormatDisplayName(scenario), options, throwOnFailure: true);
    }

    /// <summary>
    /// Executes the scene wrapped by <paramref name="row"/> headlessly
    /// and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    protected TestSceneRunResult RunTestScene(TestSceneTheoryRow row, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        return RunTestScene(row.Descriptor, row.Scenario, options);
    }

    /// <summary>
    /// Executes the scene created by <paramref name="factory"/> headlessly
    /// and throws <see cref="TestSceneFailureException"/> on failure.
    /// </summary>
    protected TestSceneRunResult RunTestScene(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return executeCore(factory, sceneName, options, throwOnFailure: true);
    }

    /// <summary>
    /// Executes <typeparamref name="TScene"/> headlessly and returns its structured result without throwing on scene failure.
    /// </summary>
    protected TestSceneRunResult TryRunTestScene<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => executeCore(static () => new TScene(), typeof(TScene).Name, options, throwOnFailure: false);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> headlessly
    /// and returns its structured result without throwing on scene failure.
    /// </summary>
    protected TestSceneRunResult TryRunTestScene(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => TryRunTestScene(descriptor, scenario: null, options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> and optional <paramref name="scenario"/>
    /// headlessly and returns its structured result without throwing on scene failure.
    /// </summary>
    protected TestSceneRunResult TryRunTestScene(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return executeCore(() => descriptor.CreateScene(scenario), descriptor.FormatDisplayName(scenario), options, throwOnFailure: false);
    }

    /// <summary>
    /// Executes the scene wrapped by <paramref name="row"/> headlessly
    /// and returns its structured result without throwing on scene failure.
    /// </summary>
    protected TestSceneRunResult TryRunTestScene(TestSceneTheoryRow row, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        return TryRunTestScene(row.Descriptor, row.Scenario, options);
    }

    /// <summary>
    /// Executes the scene created by <paramref name="factory"/> headlessly
    /// and returns its structured result without throwing on scene failure.
    /// </summary>
    protected TestSceneRunResult TryRunTestScene(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return executeCore(factory, sceneName, options, throwOnFailure: false);
    }

    private TestSceneRunResult executeCore(
        Func<TestScene> factory,
        string? sceneName,
        HeadlessTestOptions? options,
        bool throwOnFailure)
    {
        var result = HostFixture.TryRun(factory, sceneName, options ?? DefaultOptions);
        Output?.WriteLine(result.FormatDiagnosticMessage());

        if (throwOnFailure && !result.Succeeded)
            throw new TestSceneFailureException(result);

        return result;
    }
}
