using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Shared constants for serializing xUnit v3 test collections that run against SDL dummy headless hosts.
/// </summary>
/// <remarks>
/// Test assemblies can either attach <see cref="HeadlessTestHostFixture"/> at assembly level via
/// <c>[assembly: AssemblyFixture(typeof(HeadlessTestHostFixture))]</c> or define a local
/// <c>[CollectionDefinition(HeadlessTestCollections.NAME, DisableParallelization = true)]</c> implementing
/// <see cref="ICollectionFixture{TFixture}"/> for <see cref="HeadlessTestHostFixture"/>.
/// </remarks>
public static class HeadlessTestCollections
{
    /// <summary>
    /// Standard collection name used to serialize tests sharing an SDL dummy headless host.
    /// </summary>
    public const string NAME = "kajarlabs.Headless";
}
