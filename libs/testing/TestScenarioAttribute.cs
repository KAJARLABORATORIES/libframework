namespace kajarlabs.Framework.Testing;

/// <summary>
/// Marks a parameterless <see langword="void"/> method on a <see cref="TestScene"/> subclass as an
/// independently selectable test scenario discovered at compile time by <see cref="TestSceneRegistryAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class TestScenarioAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestScenarioAttribute"/> class.
    /// </summary>
    /// <param name="name">Optional display name for the scenario. Defaults to the method name when omitted.</param>
    public TestScenarioAttribute(string? name = null)
    {
        Name = name;
    }

    /// <summary>
    /// Gets or sets the display name of the scenario. Defaults to the method name when omitted.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets an optional short description of what the scenario verifies.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the explicit sort priority of this scenario within its declaring <see cref="TestScene"/>.
    /// Lower values appear first; equal values preserve deterministic declaration order.
    /// </summary>
    public int Order { get; set; }
}
