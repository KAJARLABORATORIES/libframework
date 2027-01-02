using System.Collections.Immutable;
using kajarlabs.Framework.CodeAnalysis;
using kajarlabs.Framework.Scene;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace kajarlabs.Framework.Testing.Tests;

public sealed class TestSceneRegistryGeneratorTests
{
    private static readonly Lazy<ImmutableArray<MetadataReference>> base_references = new(createBaseReferences);

    [Fact]
    public void GeneratesCreateRegistryAndRegisterAllWithNamespaceGroupAndAttributeOverrides()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace DemoApp.Tests.UI
            {
                public partial class ButtonVisualScene : TestScene
                {
                }

                [TestScene(Name = "Text Input", Group = "Controls", Description = "Verifies IME")]
                internal sealed partial class TextBoxScene : TestScene
                {
                }

                [TestScene(Hidden = true)]
                public partial class HiddenScene : TestScene
                {
                }

                public abstract partial class BaseVisualScene : TestScene
                {
                }
            }

            namespace DemoApp
            {
                [TestSceneRegistry]
                public static partial class DemoVisualRegistry
                {
                }
            }
            """;

        var result = runGenerator(source);

        Assert.Empty(result.GeneratorDiagnostics);
        Assert.Empty(result.CompilationDiagnostics);

        var (hintName, generatedText) = Assert.Single(result.GeneratedSources);
        Assert.Equal("DemoApp.DemoVisualRegistry.TestSceneRegistry.g.cs", hintName);
        Assert.Contains("new global::kajarlabs.Framework.Testing.TestSceneDescriptor(\"ButtonVisualScene\", \"UI\", static () => new global::DemoApp.Tests.UI.ButtonVisualScene(), null)", generatedText);
        Assert.Contains("new global::kajarlabs.Framework.Testing.TestSceneDescriptor(\"Text Input\", \"Controls\", static () => new global::DemoApp.Tests.UI.TextBoxScene(), \"Verifies IME\")", generatedText);
        Assert.DoesNotContain("HiddenScene", generatedText);
        Assert.DoesNotContain("BaseVisualScene", generatedText);
    }

    [Fact]
    public void ReportsKjts001WhenRegistryIsNotPartialOrGeneric()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace BadRegistry;

            [TestSceneRegistry]
            public sealed class NotPartialRegistry
            {
            }
            """;

        var result = runGenerator(source);

        var diag = Assert.Single(result.GeneratorDiagnostics);
        Assert.Equal("KJTS001", diag.Id);
        Assert.Equal(DiagnosticSeverity.Error, diag.Severity);
        Assert.Empty(result.GeneratedSources);
    }

    [Fact]
    public void ReportsKjts002WhenTestSceneAttributeAppliedToInvalidTargets()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace BadScenes;

            [TestScene]
            public sealed class NotATestScene
            {
            }

            [TestScene]
            public abstract class AbstractScene : TestScene
            {
            }

            [TestScene]
            public sealed class NoDefaultCtorScene : TestScene
            {
                public NoDefaultCtorScene(int value)
                {
                }
            }
            """;

        var result = runGenerator(source);

        Assert.Equal(3, result.GeneratorDiagnostics.Length);
        Assert.All(result.GeneratorDiagnostics, static d =>
        {
            Assert.Equal("KJTS002", d.Id);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
    }

    [Fact]
    public void GeneratesTestScenarioDescriptorsWithOrderInheritanceAndOverrides()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace DemoApp.Tests.UI
            {
                public abstract partial class BaseControlScene : TestScene
                {
                    [TestScenario("Shared Focus", Description = "Inherited focus check", Order = 5)]
                    public virtual void SharedFocus()
                    {
                    }
                }

                [TestScene(Name = "Button", Group = "UI")]
                public sealed partial class ButtonMultiScenarioScene : BaseControlScene
                {
                    [TestScenario("Second Case", Order = 2)]
                    public void CaseB()
                    {
                    }

                    [TestScenario(Order = 1)]
                    public void CaseA()
                    {
                    }

                    [TestScenario("Overridden Focus", Description = "Derived focus check", Order = 3)]
                    public override void SharedFocus()
                    {
                    }
                }
            }

            namespace DemoApp
            {
                [TestSceneRegistry]
                public static partial class MultiScenarioRegistry
                {
                }
            }
            """;

        var result = runGenerator(source);

        Assert.Empty(result.GeneratorDiagnostics);
        Assert.Empty(result.CompilationDiagnostics);

        var (_, generatedText) = Assert.Single(result.GeneratedSources);
        var caseAIndex = generatedText.IndexOf(
            "new global::kajarlabs.Framework.Testing.TestScenarioDescriptor(\"CaseA\", \"CaseA\", static scene => ((global::DemoApp.Tests.UI.ButtonMultiScenarioScene)scene).CaseA(), null, 1)",
            StringComparison.Ordinal);
        var caseBIndex = generatedText.IndexOf(
            "new global::kajarlabs.Framework.Testing.TestScenarioDescriptor(\"Second Case\", \"CaseB\", static scene => ((global::DemoApp.Tests.UI.ButtonMultiScenarioScene)scene).CaseB(), null, 2)",
            StringComparison.Ordinal);
        var focusIndex = generatedText.IndexOf(
            "new global::kajarlabs.Framework.Testing.TestScenarioDescriptor(\"Overridden Focus\", \"SharedFocus\", static scene => ((global::DemoApp.Tests.UI.ButtonMultiScenarioScene)scene).SharedFocus(), \"Derived focus check\", 3)",
            StringComparison.Ordinal);

        Assert.True(caseAIndex >= 0);
        Assert.True(caseBIndex > caseAIndex);
        Assert.True(focusIndex > caseBIndex);
        Assert.DoesNotContain("Shared Focus", generatedText);
    }

    [Fact]
    public void ReportsKjts003WhenTestScenarioAttributeAppliedToInvalidMethods()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace BadScenarios;

            public sealed class NotAScene
            {
                [TestScenario]
                public void OutsideScene()
                {
                }
            }

            public sealed partial class InvalidScenarioMethodsScene : TestScene
            {
                [TestScenario]
                public static void StaticMethod()
                {
                }

                [TestScenario]
                public void GenericMethod<T>()
                {
                }

                [TestScenario]
                public void ParameterizedMethod(int count)
                {
                }

                [TestScenario]
                public int NonVoidMethod() => 42;

                [TestScenario]
                private void PrivateMethod()
                {
                }
            }
            """;

        var result = runGenerator(source);

        Assert.Equal(6, result.GeneratorDiagnostics.Length);
        Assert.All(result.GeneratorDiagnostics, static d =>
        {
            Assert.Equal("KJTS003", d.Id);
            Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        });
    }

    [Fact]
    public void EmitsNothingWhenNoTestSceneRegistryAttributeExists()
    {
        const string source = """
            using kajarlabs.Framework.Testing;

            namespace PlainApp;

            public sealed partial class SomeScene : TestScene
            {
            }
            """;

        var result = runGenerator(source);

        Assert.Empty(result.GeneratorDiagnostics);
        Assert.Empty(result.CompilationDiagnostics);
        Assert.Empty(result.GeneratedSources);
    }

    private static GeneratorTestResult runGenerator(string source)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
        var syntaxTree = CSharpSyntaxTree.ParseText(source, parseOptions);

        var compilation = CSharpCompilation.Create(
            "TestingRegistryGeneratorTestsAssembly",
            [syntaxTree],
            base_references.Value,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                generalDiagnosticOption: ReportDiagnostic.Error));

        var generator = new TestSceneRegistryGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [generator.AsSourceGenerator()],
            parseOptions: parseOptions);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);
        var runResult = driver.GetRunResult();

        var generatedSources = runResult.Results
            .SelectMany(static r => r.GeneratedSources)
            .Select(static s => (s.HintName, s.SourceText.ToString()))
            .ToImmutableArray();

        return new GeneratorTestResult(outputCompilation, generatorDiagnostics, outputCompilation.GetDiagnostics(), generatedSources);
    }

    private static ImmutableArray<MetadataReference> createBaseReferences()
    {
        var builder = ImmutableArray.CreateBuilder<MetadataReference>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (var path in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (seen.Add(path))
                    builder.Add(MetadataReference.CreateFromFile(path));
            }
        }

        addAssemblyReference(builder, seen, typeof(Drawable).Assembly.Location);
        addAssemblyReference(builder, seen, typeof(TestScene).Assembly.Location);

        return builder.ToImmutable();
    }

    private static void addAssemblyReference(
        ImmutableArray<MetadataReference>.Builder builder,
        HashSet<string> seen,
        string location)
    {
        if (!string.IsNullOrEmpty(location) && seen.Add(location))
            builder.Add(MetadataReference.CreateFromFile(location));
    }

    private sealed record GeneratorTestResult(
        Compilation OutputCompilation,
        ImmutableArray<Diagnostic> GeneratorDiagnostics,
        ImmutableArray<Diagnostic> CompilationDiagnostics,
        ImmutableArray<(string HintName, string Text)> GeneratedSources);
}
