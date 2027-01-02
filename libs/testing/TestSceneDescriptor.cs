namespace kajarlabs.Framework.Testing;

/// <summary>
/// NativeAOT-safe descriptor pairing display metadata with a factory delegate for instantiating a <see cref="TestScene"/>
/// and its optional compile-time discovered <see cref="TestScenarioDescriptor"/> list.
/// </summary>
public sealed class TestSceneDescriptor
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneDescriptor"/> class.
    /// </summary>
    /// <param name="name">The display name of the test scene.</param>
    /// <param name="group">The group or category name for organizing scenes.</param>
    /// <param name="factory">A factory delegate creating a fresh instance of the test scene.</param>
    /// <param name="description">An optional short description of what the scene verifies.</param>
    public TestSceneDescriptor(string name, string group, Func<TestScene> factory, string? description = null)
        : this(name, group, factory, description, scenarios: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneDescriptor"/> class with explicit scenario descriptors.
    /// </summary>
    /// <param name="name">The display name of the test scene.</param>
    /// <param name="group">The group or category name for organizing scenes.</param>
    /// <param name="factory">A factory delegate creating a fresh instance of the test scene.</param>
    /// <param name="description">An optional short description of what the scene verifies.</param>
    /// <param name="scenarios">Optional ordered list of scenarios belonging to this scene.</param>
    public TestSceneDescriptor(
        string name,
        string group,
        Func<TestScene> factory,
        string? description,
        IReadOnlyList<TestScenarioDescriptor>? scenarios)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(factory);

        Name = name;
        Group = group;
        Factory = factory;
        Description = string.IsNullOrWhiteSpace(description) ? null : description;
        FullName = string.IsNullOrWhiteSpace(group) ? name : $"{group}/{name}";
        Scenarios = copyScenarios(scenarios);
    }

    /// <summary>
    /// Gets the display name of the test scene.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the group or category name of the test scene.
    /// </summary>
    public string Group { get; }

    /// <summary>
    /// Gets the factory delegate creating a fresh <see cref="TestScene"/> instance.
    /// </summary>
    public Func<TestScene> Factory { get; }

    /// <summary>
    /// Gets an optional short description of the test scene.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Gets the formatted <c>Group/Name</c> identifier (or <see cref="Name"/> if <see cref="Group"/> is empty).
    /// </summary>
    public string FullName { get; }

    /// <summary>
    /// Gets the ordered list of scenarios declared by this scene, or an empty list for single-sequence scenes.
    /// </summary>
    public IReadOnlyList<TestScenarioDescriptor> Scenarios { get; }

    /// <summary>
    /// Creates a fresh <see cref="TestScene"/> instance and, when <paramref name="scenario"/> is provided,
    /// invokes <see cref="TestScenarioDescriptor.RegisterSteps"/> on it prior to mounting.
    /// </summary>
    public TestScene CreateScene(TestScenarioDescriptor? scenario = null)
    {
        var scene = Factory();

        if (scenario is null)
            return scene;

        try
        {
            scenario.RegisterSteps(scene);
            return scene;
        }
        catch
        {
            scene.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Finds a scenario matching <paramref name="nameOrMethodName"/> case-insensitively by
    /// <see cref="TestScenarioDescriptor.Name"/> or <see cref="TestScenarioDescriptor.MethodName"/>.
    /// </summary>
    public TestScenarioDescriptor? FindScenario(string nameOrMethodName)
    {
        if (string.IsNullOrWhiteSpace(nameOrMethodName))
            return null;

        var trimmed = nameOrMethodName.AsSpan().Trim();

        for (var i = 0; i < Scenarios.Count; i++)
        {
            var candidate = Scenarios[i];

            if (candidate.Name.AsSpan().Equals(trimmed, StringComparison.OrdinalIgnoreCase)
                || candidate.MethodName.AsSpan().Equals(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Formats a human-readable display name for this scene and an optional <paramref name="scenario"/>.
    /// </summary>
    public string FormatDisplayName(TestScenarioDescriptor? scenario)
        => scenario is null ? FullName : $"{FullName} :: {scenario.Name}";

    /// <inheritdoc />
    public override string ToString() => FullName;

    private static TestScenarioDescriptor[] copyScenarios(IReadOnlyList<TestScenarioDescriptor>? scenarios)
    {
        if (scenarios is null || scenarios.Count == 0)
            return [];

        var copy = new TestScenarioDescriptor[scenarios.Count];

        for (var i = 0; i < scenarios.Count; i++)
        {
            copy[i] = scenarios[i] ?? throw new ArgumentNullException(nameof(scenarios), "Scenario list cannot contain null entries.");
        }

        return copy;
    }
}
