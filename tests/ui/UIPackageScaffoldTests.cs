using System.Reflection;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.UI.Tests;

public sealed class UIPackageScaffoldTests
{
    [Fact]
    public void UIAssemblyIsAotCompatibleAndDependsOnlyOnFramework()
    {
        var assembly = typeof(UIModule).Assembly;
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();

        Assert.Equal("kajarlabs.Framework.UI", UIModule.PACKAGE_ID);
        Assert.Equal(typeof(CompositeDrawable), UIModule.SeamContractType);
        Assert.Contains(metadata, static attr => attr.Key == "IsAotCompatible" && attr.Value == "True");
        Assert.Contains(metadata, static attr => attr.Key == "IsTrimmable" && attr.Value == "True");

        var referencedAssemblies = assembly.GetReferencedAssemblies();
        Assert.Contains(referencedAssemblies, static name => name.Name == "kajarlabs.Framework");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "SDL3-CS");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.Scene.Transforms");
    }
}
