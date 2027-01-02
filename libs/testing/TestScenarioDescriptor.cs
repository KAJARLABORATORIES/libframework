namespace kajarlabs.Framework.Testing;

/// <summary>
/// NativeAOT-safe descriptor pairing display metadata with a compile-time delegate that registers
/// a scenario's steps on a freshly instantiated <see cref="TestScene"/>.
/// </summary>
public sealed class TestScenarioDescriptor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestScenarioDescriptor"/> class.
    /// </summary>
    /// <param name="name">The display name of the scenario.</param>
    /// <param name="methodName">The declaring method identifier or stable logical identifier.</param>
    /// <param name="registerSteps">A delegate that registers this scenario's steps on the target <see cref="TestScene"/>.</param>
    /// <param name="description">An optional short description of what the scenario verifies.</param>
    /// <param name="order">The explicit sort priority within the declaring scene.</param>
    public TestScenarioDescriptor(
        string name,
        string methodName,
        Action<TestScene> registerSteps,
        string? description = null,
        int order = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodName);
        ArgumentNullException.ThrowIfNull(registerSteps);

        Name = name;
        MethodName = methodName;
        RegisterSteps = registerSteps;
        Description = string.IsNullOrWhiteSpace(description) ? null : description;
        Order = order;
    }

    /// <summary>
    /// Gets the display name of the scenario.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the method or stable logical identifier of the scenario.
    /// </summary>
    public string MethodName { get; }

    /// <summary>
    /// Gets the delegate that registers this scenario's steps onto a <see cref="TestScene"/> instance.
    /// </summary>
    public Action<TestScene> RegisterSteps { get; }

    /// <summary>
    /// Gets an optional short description of what the scenario verifies.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Gets the explicit sort priority of the scenario within its declaring <see cref="TestScene"/>.
    /// </summary>
    public int Order { get; }

    /// <inheritdoc />
    public override string ToString() => Name;
}
