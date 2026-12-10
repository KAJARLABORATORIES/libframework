namespace kajarlabs.Framework.Testing;

/// <summary>
/// NativeAOT-safe descriptor pairing display metadata with a factory delegate for instantiating a <see cref="TestScene"/>.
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
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(factory);

        Name = name;
        Group = group;
        Factory = factory;
        Description = string.IsNullOrWhiteSpace(description) ? null : description;
        FullName = string.IsNullOrWhiteSpace(group) ? name : $"{group}/{name}";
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

    /// <inheritdoc />
    public override string ToString() => FullName;
}
