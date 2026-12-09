using System.Reflection;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestingPackageScaffoldTests
{
    [Fact]
    public void TestingAssemblyIsAotCompatibleAndDependsOnlyOnFramework()
    {
        var assembly = typeof(TestingModule).Assembly;
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();

        Assert.Equal("kajarlabs.Framework.Testing", TestingModule.PACKAGE_ID);
        Assert.Equal(typeof(Container), TestingModule.SeamContractType);
        Assert.Contains(metadata, static attr => attr.Key == "IsAotCompatible" && attr.Value == "True");
        Assert.Contains(metadata, static attr => attr.Key == "IsTrimmable" && attr.Value == "True");

        var referencedAssemblies = assembly.GetReferencedAssemblies();
        Assert.Contains(referencedAssemblies, static name => name.Name == "kajarlabs.Framework");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "SDL3-CS");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.UI");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name is not null && name.Name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
    }
}
