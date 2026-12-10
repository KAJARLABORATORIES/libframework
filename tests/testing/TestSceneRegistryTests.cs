namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestSceneRegistryTests
{
    [Fact]
    public void ExplicitRegistrationSortsDeterministicallyAndFiltersWithoutCaseSensitivity()
    {
        var registry = new TestSceneRegistry();
        registry
            .Register<BetaScene>(name: "Beta", group: "UI", description: "Second UI scene")
            .Register<AlphaScene>(name: "Alpha", group: "Audio", description: "Audio scene")
            .Register<GammaScene>(name: "Alpha", group: "UI");

        var scenes = registry.Scenes;
        Assert.Equal(3, scenes.Count);
        Assert.Equal("Audio/Alpha", scenes[0].FullName);
        Assert.Equal("UI/Alpha", scenes[1].FullName);
        Assert.Equal("UI/Beta", scenes[2].FullName);

        var filtered = new List<TestSceneDescriptor>();
        registry.Filter("ui", filtered);
        Assert.Equal(["UI/Alpha", "UI/Beta"], filtered.Select(static d => d.FullName).ToArray());

        registry.Filter("  beta ", filtered);
        var single = Assert.Single(filtered);
        Assert.Equal("UI/Beta", single.FullName);

        registry.Filter(null, filtered);
        Assert.Equal(3, filtered.Count);
    }

    [Fact]
    public void SourceGeneratedRegistryDiscoversAccessibleScenesHonorsAttributesAndInstantiatesWithoutReflection()
    {
        var registry = GeneratedAssemblyVisualRegistry.CreateRegistry();

        var descriptors = registry.Scenes;
        Assert.Contains(descriptors, static d => d.Name == nameof(DefaultMetadataScene) && d.Group == "Tests");
        Assert.Contains(descriptors, static d =>
            d.Name == "Custom Scene"
            && d.Group == "CustomGroup"
            && d.Description == "Explicitly annotated scene");
        Assert.DoesNotContain(descriptors, static d => d.Name == nameof(HiddenTestScene));
        Assert.DoesNotContain(descriptors, static d => d.Name == nameof(ParameterizedTestScene));

        var custom = descriptors.Single(static d => d.Name == "Custom Scene");
        using var instance = custom.Factory();
        Assert.IsType<AnnotatedMetadataScene>(instance);
    }

    private sealed partial class AlphaScene : TestScene
    {
    }

    private sealed partial class BetaScene : TestScene
    {
    }

    private sealed partial class GammaScene : TestScene
    {
    }
}

[TestSceneRegistry]
internal static partial class GeneratedAssemblyVisualRegistry
{
}

internal sealed partial class DefaultMetadataScene : TestScene
{
}

[TestScene(Name = "Custom Scene", Group = "CustomGroup", Description = "Explicitly annotated scene")]
internal sealed partial class AnnotatedMetadataScene : TestScene
{
}

[TestScene(Hidden = true)]
internal sealed partial class HiddenTestScene : TestScene
{
}

internal sealed partial class ParameterizedTestScene : TestScene
{
    public ParameterizedTestScene(int value)
    {
        AddStep("unused", () => _ = value);
    }
}
