using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Wraps a <see cref="TestSceneDescriptor"/> for use as an xUnit v3 <see cref="TheoryData{T}"/> row
/// with human-readable <c>Group/Name</c> display formatting in <c>dotnet test</c> and Test Explorer.
/// </summary>
public sealed class TestSceneTheoryRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestSceneTheoryRow"/> class.
    /// </summary>
    /// <param name="descriptor">The scene descriptor represented by this theory row.</param>
    public TestSceneTheoryRow(TestSceneDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        Descriptor = descriptor;
    }

    /// <summary>
    /// Gets the underlying <see cref="TestSceneDescriptor"/>.
    /// </summary>
    public TestSceneDescriptor Descriptor { get; }

    /// <summary>
    /// Gets the display name of the scene.
    /// </summary>
    public string Name => Descriptor.Name;

    /// <summary>
    /// Gets the group or category name of the scene.
    /// </summary>
    public string Group => Descriptor.Group;

    /// <summary>
    /// Gets the formatted <c>Group/Name</c> identifier.
    /// </summary>
    public string FullName => Descriptor.FullName;

    /// <inheritdoc />
    public override string ToString() => Descriptor.FullName;
}
