using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Xunit.Tests;

[Collection(HeadlessTestCollections.NAME)]
public sealed class TestSceneRegistryTheoryTests : TestSceneTestBase
{
    public TestSceneRegistryTheoryTests(HeadlessTestHostFixture fixture, ITestOutputHelper output)
        : base(fixture, output)
    {
    }

    public static TheoryData<TestSceneTheoryRow> AllDiscoveredScenes()
        => TestSceneTheoryData.FromRegistry(AdapterSampleRegistry.CreateRegistry());

    [Theory]
    [MemberData(nameof(AllDiscoveredScenes))]
    public void SharedVisualScenesRunUnderDotnetTest(TestSceneTheoryRow scene)
    {
        var result = RunTestScene(scene);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void TheoryDataSupportsFilteringAndDisplayFormatting()
    {
        var registry = AdapterSampleRegistry.CreateRegistry();
        var filtered = TestSceneTheoryData.FromRegistry(registry, "Layout");

        var row = Assert.Single(filtered);
        var theoryRow = Assert.IsType<TestSceneTheoryRow>(row.Data);
        Assert.Equal("Layout/Centered Box", theoryRow.ToString());
        Assert.Equal("Layout", theoryRow.Group);
        Assert.Equal("Centered Box", theoryRow.Name);
    }
}

[TestSceneRegistry]
internal static partial class AdapterSampleRegistry
{
}

[TestScene(Name = "Centered Box", Group = "Layout")]
internal sealed partial class SampleCenteredBoxVisualScene : TestScene
{
    private readonly Box box = new()
    {
        Anchor = Anchor.Centre,
        Origin = Anchor.Centre,
        Size = new Vector2(100f, 80f),
        Color = Color4.FromRgba(0x38BDF8FF),
    };

    public SampleCenteredBoxVisualScene()
    {
        AddStep("add centered box", () => Add(box));
        AddAssert("box is centered in parent", () =>
        {
            TestAssert.True(Vector2.Distance(ScreenSpaceDrawQuad.Center, box.ScreenSpaceDrawQuad.Center) < 0.01f);
        });
    }
}

[TestScene(Name = "Hover Response", Group = "Input")]
internal sealed partial class SampleHoverInputVisualScene : ManualInputTestScene
{
    private readonly HoverBox box = new()
    {
        Position = new Vector2(20f, 20f),
        Size = new Vector2(100f, 50f),
    };

    public SampleHoverInputVisualScene()
    {
        AddStep("add hover box", () => Add(box));
        AddStep("hover box", () => MoveMouseTo(box));
        AddAssert("hover is active", () => TestAssert.True(box.IsHovered));
    }

    private sealed class HoverBox : Box
    {
        public override bool HandlePositionalInput => true;
    }
}
