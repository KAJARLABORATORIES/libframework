using kajarlabs.Framework.Testing.Xunit;

[assembly: AssemblyFixture(typeof(HeadlessTestHostFixture))]

namespace kajarlabs.Framework.VisualTests.Tests;

[CollectionDefinition(HeadlessTestCollections.NAME, DisableParallelization = true)]
public sealed class HeadlessTestCollectionDefinition
{
}
