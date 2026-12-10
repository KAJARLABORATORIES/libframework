using kajarlabs.Framework.Testing.Xunit;

[assembly: AssemblyFixture(typeof(HeadlessTestHostFixture))]

namespace kajarlabs.Framework.Testing.Xunit.Tests;

[CollectionDefinition(HeadlessTestCollections.NAME, DisableParallelization = true)]
public sealed class HeadlessTestCollectionDefinition
{
}
