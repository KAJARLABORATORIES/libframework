namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// xUnit v3 fixture owning a reusable, serialized <see cref="HeadlessTestHost"/> so test classes
/// and theories share a single SDL dummy host with strict per-scene state isolation.
/// </summary>
public sealed class HeadlessTestHostFixture : IDisposable
{
    /// <summary>
    /// Gets the reusable headless test host owned by this fixture.
    /// </summary>
    public HeadlessTestHost Host { get; } = new();

    /// <summary>
    /// Executes <typeparamref name="TScene"/> on <see cref="Host"/> and throws
    /// <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => Host.Run<TScene>(options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> on <see cref="Host"/>
    /// and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => Host.Run(descriptor, options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> and optional <paramref name="scenario"/>
    /// on <see cref="Host"/> and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
        => Host.Run(descriptor, scenario, options);

    /// <summary>
    /// Executes the scene wrapped by <paramref name="row"/> on <see cref="Host"/>
    /// and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(TestSceneTheoryRow row, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Host.Run(row.Descriptor, row.Scenario, options);
    }

    /// <summary>
    /// Executes the scene created by <paramref name="factory"/> on <see cref="Host"/>
    /// and throws <see cref="TestSceneFailureException"/> if the scene fails.
    /// </summary>
    public TestSceneRunResult Run(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
        => Host.Run(factory, sceneName, options);

    /// <summary>
    /// Executes <typeparamref name="TScene"/> on <see cref="Host"/> and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun<TScene>(HeadlessTestOptions? options = null)
        where TScene : TestScene, new()
        => Host.TryRun<TScene>(options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> on <see cref="Host"/>
    /// and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(TestSceneDescriptor descriptor, HeadlessTestOptions? options = null)
        => Host.TryRun(descriptor, options);

    /// <summary>
    /// Executes the scene described by <paramref name="descriptor"/> and optional <paramref name="scenario"/>
    /// on <see cref="Host"/> and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(
        TestSceneDescriptor descriptor,
        TestScenarioDescriptor? scenario,
        HeadlessTestOptions? options = null)
        => Host.TryRun(descriptor, scenario, options);

    /// <summary>
    /// Executes the scene wrapped by <paramref name="row"/> on <see cref="Host"/>
    /// and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(TestSceneTheoryRow row, HeadlessTestOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Host.TryRun(row.Descriptor, row.Scenario, options);
    }

    /// <summary>
    /// Executes the scene created by <paramref name="factory"/> on <see cref="Host"/>
    /// and returns its structured result.
    /// </summary>
    public TestSceneRunResult TryRun(Func<TestScene> factory, string? sceneName = null, HeadlessTestOptions? options = null)
        => Host.TryRun(factory, sceneName, options);

    /// <inheritdoc />
    public void Dispose() => Host.Dispose();
}
