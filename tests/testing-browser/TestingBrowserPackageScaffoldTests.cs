using System.Reflection;

namespace kajarlabs.Framework.Testing.Browser.Tests;

public sealed class TestingBrowserPackageScaffoldTests
{
    [Fact]
    public void TestingBrowserAssemblyIsAotCompatibleAndDependsOnlyOnTestingAndUI()
    {
        var assembly = typeof(TestingBrowserModule).Assembly;
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();

        Assert.Equal("kajarlabs.Framework.Testing.Browser", TestingBrowserModule.PACKAGE_ID);
        Assert.Equal(typeof(TestScene), TestingBrowserModule.TestingSeamType);
        Assert.Equal(typeof(UI.Button), TestingBrowserModule.UISeamType);
        Assert.Contains(metadata, static attr => attr.Key == "IsAotCompatible" && attr.Value == "True");
        Assert.Contains(metadata, static attr => attr.Key == "IsTrimmable" && attr.Value == "True");

        var referencedAssemblies = assembly.GetReferencedAssemblies();
        Assert.Contains(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.Testing");
        Assert.Contains(referencedAssemblies, static name => name.Name == "kajarlabs.Framework.UI");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name == "SDL3-CS");
        Assert.DoesNotContain(referencedAssemblies, static name => name.Name is not null && name.Name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
    }
}
