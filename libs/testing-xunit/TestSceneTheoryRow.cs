using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Wraps a <see cref="TestSceneDescriptor"/> and optional <see cref="TestScenarioDescriptor"/>
/// for use as an xUnit v3 <see cref="TheoryData{T}"/> row with human-readable
/// <c>Group/Name</c> or <c>Group/Name :: Scenario</c> display formatting in <c>dotnet test</c> and Test Explorer.
/// </summary>
public sealed class TestSceneTheoryRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneTheoryRow"/> class.
    /// </summary>
    /// <param name="descriptor">The scene descriptor represented by this theory row.</param>
    /// <param name="scenario">Optional scenario descriptor within <paramref name="descriptor"/>.</param>
    public TestSceneTheoryRow(TestSceneDescriptor descriptor, TestScenarioDescriptor? scenario = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        Descriptor = descriptor;
        Scenario = scenario;
    }

    /// <summary>
    /// Gets the underlying <see cref="TestSceneDescriptor"/>.
    /// </summary>
    public TestSceneDescriptor Descriptor { get; }

    /// <summary>
    /// Gets the optional <see cref="TestScenarioDescriptor"/> executed by this row,
    /// or <see langword="null"/> for single-sequence scenes.
    /// </summary>
    public TestScenarioDescriptor? Scenario { get; }

    /// <summary>
    /// Gets the display name of the scene.
    /// </summary>
    public string Name => Descriptor.Name;

    /// <summary>
    /// Gets the group or category name of the scene.
    /// </summary>
    public string Group => Descriptor.Group;

    /// <summary>
    /// Gets the display name of <see cref="Scenario"/>, if present.
    /// </summary>
    public string? ScenarioName => Scenario?.Name;

    /// <summary>
    /// Gets the formatted <c>Group/Name</c> or <c>Group/Name :: Scenario</c> identifier.
    /// </summary>
    public string FullName => Descriptor.FormatDisplayName(Scenario);

    /// <inheritdoc />
    public override string ToString() => FullName;
}
