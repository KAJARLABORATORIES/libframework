using System.Reflection;

namespace kajarlabs.Framework.Testing.Xunit.Tests;

public sealed class TestingXunitPackageScaffoldTests
{
    [Fact]
    public void TestingXunitAssemblyDependsOnlyOnTestingAndXunitExtensibilityCore()
    {
        var assembly = typeof(TestingXunitModule).Assembly;

        Assert.Equal("kajarlabs.Framework.Testing.Xunit", TestingXunitModule.PACKAGE_ID);
        Assert.Equal(typeof(TestScene), TestingXunitModule.SeamContractType);

        var referencedAssemblies = assembly.GetReferencedAssemblies();
        Assert.Contains(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.Testing");
        Assert.Contains(referencedAssemblies, static name => name.Name == "xunit.v3.core");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "SDL3-CS");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.UI");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name is not null && name.Name.StartsWith("xunit.v3.runner", StringComparison.OrdinalIgnoreCase));
    }
}
