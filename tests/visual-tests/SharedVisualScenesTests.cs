using kajarlabs.Framework.Testing.Xunit;

namespace kajarlabs.Framework.Samples.VisualTests.Tests;

[Collection(HeadlessTestCollections.NAME)]
public sealed class SharedVisualScenesTests : TestSceneTestBase
{
    public SharedVisualScenesTests(HeadlessTestHostFixture fixture, ITestOutputHelper output)
        : base(fixture, output)
    {
    }

    public static TheoryData<TestSceneTheoryRow> AllSharedVisualScenes()
        => TestSceneTheoryData.FromRegistry(VisualTestScenesRegistry.CreateRegistry());

    [Theory]
    [MemberData(nameof(AllSharedVisualScenes))]
    public void SharedVisualScenePassesUnderDotnetTest(TestSceneTheoryRow scene)
    {
        var result = RunTestScene(scene);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void VisualTestRegistryDiscoversExpectedSharedScenes()
    {
        var registry = VisualTestScenesRegistry.CreateRegistry();
        Assert.Equal(4, registry.Scenes.Count);
    }
}
