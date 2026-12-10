namespace kajarlabs.Framework.Testing;

/// <summary>
/// Opts a <see langword="partial"/> class into compile-time, NativeAOT-safe <see cref="TestScene"/> discovery.
/// The <c>kajarlabs.Framework.CodeAnalysis</c> source generator emits <c>CreateRegistry()</c> and
/// <c>RegisterAll(TestSceneRegistry)</c> for all accessible concrete <see cref="TestScene"/> subclasses
/// with parameterless constructors in the compilation assembly.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class TestSceneRegistryAttribute : Attribute
{
}
