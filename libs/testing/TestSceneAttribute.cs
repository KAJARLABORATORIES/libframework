namespace kajarlabs.Framework.Testing;

/// <summary>
/// Optional metadata controlling how a <see cref="TestScene"/> subclass is registered
/// by the compile-time <see cref="TestSceneRegistryAttribute"/> source generator.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class TestSceneAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the display name of the scene. Defaults to the class name when omitted.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the logical group or category name of the scene.
    /// Defaults to the final segment of the declaring namespace when omitted.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    /// Gets or sets an optional short description displayed in visual test browsers.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether compile-time registry generation should omit this scene.
    /// </summary>
    public bool Hidden { get; set; }
}
