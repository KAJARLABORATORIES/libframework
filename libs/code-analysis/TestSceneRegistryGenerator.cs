using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace kajarlabs.Framework.CodeAnalysis;

[Generator(LanguageNames.CSharp)]
public sealed class TestSceneRegistryGenerator : IIncrementalGenerator
{
    private const string test_scene_metadata_name = "kajarlabs.Framework.Testing.TestScene";
    private const string test_scene_attribute_metadata_name = "kajarlabs.Framework.Testing.TestSceneAttribute";
    private const string registry_attribute_metadata_name = "kajarlabs.Framework.Testing.TestSceneRegistryAttribute";

    private static readonly SymbolDisplayFormat fully_qualified_format = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes
                              | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var registries = context.SyntaxProvider.ForAttributeWithMetadataName(
            registry_attribute_metadata_name,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (ctx, ct) => extractRegistryTarget(ctx, ct))
            .Where(static item => item.HasValue)
            .Select(static (item, _) => item!.Value);

        var explicitSceneDiagnostics = context.SyntaxProvider.ForAttributeWithMetadataName(
            test_scene_attribute_metadata_name,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (ctx, ct) => validateExplicitTestSceneAttribute(ctx, ct))
            .Where(static item => item.HasValue)
            .Select(static (item, _) => item!.Value);

        var discoveredScenes = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
            transform: static (ctx, ct) => extractDiscoveredScene(ctx, ct))
            .Where(static item => item.HasValue)
            .Select(static (item, _) => item!.Value);

        var combined = registries.Collect()
            .Combine(discoveredScenes.Collect())
            .Combine(explicitSceneDiagnostics.Collect());

        context.RegisterSourceOutput(combined, static (spc, tuple) =>
        {
            emitAll(spc, tuple.Left.Left, tuple.Left.Right, tuple.Right);
        });
    }

    private static RegistryTargetModel? extractRegistryTarget(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol)
            return null;

        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticData>();
        var canGenerate = typeSymbol.TypeKind == TypeKind.Class && !typeSymbol.IsGenericType;

        if (!canGenerate)
        {
            diagnostics.Add(DiagnosticData.Create(
                DiagnosticRule.InvalidTestSceneRegistryTarget,
                getTypeIdentifierLocation(typeSymbol, cancellationToken),
                typeSymbol.Name));
        }

        var enclosingBuilder = ImmutableArray.CreateBuilder<EnclosingTypeEntry>();
        var currentEnclosing = typeSymbol.ContainingType;

        while (currentEnclosing is not null)
        {
            if (currentEnclosing.IsGenericType || !isDeclaredPartial(currentEnclosing, cancellationToken))
            {
                canGenerate = false;
                diagnostics.Add(DiagnosticData.Create(
                    DiagnosticRule.InvalidTestSceneRegistryTarget,
                    getTypeIdentifierLocation(typeSymbol, cancellationToken),
                    typeSymbol.Name));
                break;
            }

            enclosingBuilder.Add(new EnclosingTypeEntry(getTypeKeyword(currentEnclosing), currentEnclosing.Name));
            currentEnclosing = currentEnclosing.ContainingType;
        }

        if (canGenerate && !isDeclaredPartial(typeSymbol, cancellationToken))
        {
            canGenerate = false;
            diagnostics.Add(DiagnosticData.Create(
                DiagnosticRule.InvalidTestSceneRegistryTarget,
                getTypeIdentifierLocation(typeSymbol, cancellationToken),
                typeSymbol.Name));
        }

        enclosingBuilder.Reverse();

        var ns = typeSymbol.ContainingNamespace is { IsGlobalNamespace: false } containingNs
            ? containingNs.ToDisplayString()
            : null;

        return new RegistryTargetModel(
            hintName: buildHintName(typeSymbol),
            @namespace: ns,
            enclosingTypes: new EquatableArray<EnclosingTypeEntry>(enclosingBuilder.ToImmutable()),
            typeName: typeSymbol.Name,
            typeKeyword: getTypeKeyword(typeSymbol),
            isStatic: typeSymbol.IsStatic,
            canGenerate: canGenerate,
            diagnostics: new EquatableArray<DiagnosticData>(diagnostics.ToImmutable()));
    }

    private static DiagnosticData? validateExplicitTestSceneAttribute(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol)
            return null;

        var compilation = context.SemanticModel.Compilation;
        var testSceneType = compilation.GetTypeByMetadataName(test_scene_metadata_name);

        if (testSceneType is null)
            return null;

        var attrLocation = context.Attributes.Length > 0
            ? context.Attributes[0].ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()
            : null;
        var location = attrLocation ?? getTypeIdentifierLocation(typeSymbol, cancellationToken);

        if (typeSymbol.TypeKind != TypeKind.Class)
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type must be a class");

        if (typeSymbol.IsAbstract)
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type must not be abstract");

        if (typeSymbol.IsGenericType)
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type must not be generic");

        if (!derivesFrom(typeSymbol, testSceneType))
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type must derive from TestScene");

        if (!isAccessibleFromAssemblyRoot(typeSymbol))
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type and all enclosing types must be public or internal");

        if (!hasAccessibleParameterlessConstructor(typeSymbol))
            return DiagnosticData.Create(DiagnosticRule.InvalidTestSceneTarget, location, typeSymbol.Name, "type must have an accessible parameterless constructor");

        return null;
    }

    private static DiscoveredSceneModel? extractDiscoveredScene(
        GeneratorSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken) is not INamedTypeSymbol typeSymbol)
            return null;

        var compilation = context.SemanticModel.Compilation;
        var testSceneType = compilation.GetTypeByMetadataName(test_scene_metadata_name);

        if (testSceneType is null)
            return null;

        if (typeSymbol.IsAbstract || typeSymbol.IsGenericType || typeSymbol.TypeKind != TypeKind.Class)
            return null;

        if (!derivesFrom(typeSymbol, testSceneType))
            return null;

        if (!isAccessibleFromAssemblyRoot(typeSymbol) || !hasAccessibleParameterlessConstructor(typeSymbol))
            return null;

        string? explicitName = null;
        string? explicitGroup = null;
        string? explicitDescription = null;
        var hidden = false;
        var testSceneAttrType = compilation.GetTypeByMetadataName(test_scene_attribute_metadata_name);

        if (testSceneAttrType is not null)
        {
            foreach (var attr in typeSymbol.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attr.AttributeClass, testSceneAttrType))
                    continue;

                foreach (var named in attr.NamedArguments)
                {
                    switch (named.Key)
                    {
                        case "Name":
                            explicitName = named.Value.Value as string;
                            break;
                        case "Group":
                            explicitGroup = named.Value.Value as string;
                            break;
                        case "Description":
                            explicitDescription = named.Value.Value as string;
                            break;
                        case "Hidden":
                            hidden = named.Value.Value is true;
                            break;
                    }
                }

                break;
            }
        }

        if (hidden)
            return null;

        var name = string.IsNullOrWhiteSpace(explicitName) ? typeSymbol.Name : explicitName!;
        var group = explicitGroup ?? inferGroupFromNamespace(typeSymbol.ContainingNamespace);
        var description = string.IsNullOrWhiteSpace(explicitDescription) ? null : explicitDescription;

        return new DiscoveredSceneModel(
            fullyQualifiedTypeName: typeSymbol.ToDisplayString(fully_qualified_format),
            name: name,
            group: group,
            description: description);
    }

    private static void emitAll(
        SourceProductionContext spc,
        ImmutableArray<RegistryTargetModel> registries,
        ImmutableArray<DiscoveredSceneModel> discoveredScenes,
        ImmutableArray<DiagnosticData> explicitDiagnostics)
    {
        if (!explicitDiagnostics.IsDefaultOrEmpty)
        {
            foreach (var diag in explicitDiagnostics)
                spc.ReportDiagnostic(diag.ToDiagnostic());
        }

        if (registries.IsDefaultOrEmpty)
            return;

        var uniqueScenes = new SortedDictionary<string, DiscoveredSceneModel>(StringComparer.Ordinal);

        if (!discoveredScenes.IsDefaultOrEmpty)
        {
            foreach (var scene in discoveredScenes)
            {
                if (!uniqueScenes.ContainsKey(scene.FullyQualifiedTypeName))
                    uniqueScenes.Add(scene.FullyQualifiedTypeName, scene);
            }
        }

        var orderedScenes = new List<DiscoveredSceneModel>(uniqueScenes.Values);
        orderedScenes.Sort(static (a, b) =>
        {
            var groupCmp = StringComparer.OrdinalIgnoreCase.Compare(a.Group, b.Group);
            if (groupCmp != 0) return groupCmp;
            groupCmp = StringComparer.Ordinal.Compare(a.Group, b.Group);
            if (groupCmp != 0) return groupCmp;
            var nameCmp = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            if (nameCmp != 0) return nameCmp;
            nameCmp = StringComparer.Ordinal.Compare(a.Name, b.Name);
            return nameCmp != 0 ? nameCmp : StringComparer.Ordinal.Compare(a.FullyQualifiedTypeName, b.FullyQualifiedTypeName);
        });

        foreach (var registry in registries)
        {
            foreach (var diag in registry.Diagnostics)
                spc.ReportDiagnostic(diag.ToDiagnostic());

            if (!registry.CanGenerate)
                continue;

            var source = renderRegistrySource(registry, orderedScenes);
            spc.AddSource(registry.HintName, SourceText.From(source, Encoding.UTF8));
        }
    }

    private static string renderRegistrySource(RegistryTargetModel registry, List<DiscoveredSceneModel> scenes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();

        var indent = 0;

        if (registry.Namespace is not null)
        {
            sb.Append("namespace ").AppendLine(registry.Namespace);
            sb.AppendLine("{");
            indent++;
        }

        foreach (var enclosing in registry.EnclosingTypes)
        {
            appendIndent(sb, indent);
            sb.Append("partial ").Append(enclosing.Keyword).Append(' ').AppendLine(enclosing.Name);
            appendIndent(sb, indent);
            sb.AppendLine("{");
            indent++;
        }

        appendIndent(sb, indent);
        if (registry.IsStatic)
            sb.Append("static ");
        sb.Append("partial ").Append(registry.TypeKeyword).Append(' ').AppendLine(registry.TypeName);
        appendIndent(sb, indent);
        sb.AppendLine("{");
        indent++;

        appendIndent(sb, indent);
        sb.AppendLine("/// <summary>");
        appendIndent(sb, indent);
        sb.AppendLine("/// Creates a new <see cref=\"global::kajarlabs.Framework.Testing.TestSceneRegistry\"/> populated with all discovered scenes.");
        appendIndent(sb, indent);
        sb.AppendLine("/// </summary>");
        appendIndent(sb, indent);
        sb.AppendLine("public static global::kajarlabs.Framework.Testing.TestSceneRegistry CreateRegistry()");
        appendIndent(sb, indent);
        sb.AppendLine("{");
        indent++;
        appendIndent(sb, indent);
        sb.AppendLine("var registry = new global::kajarlabs.Framework.Testing.TestSceneRegistry();");
        appendIndent(sb, indent);
        sb.AppendLine("RegisterAll(registry);");
        appendIndent(sb, indent);
        sb.AppendLine("return registry;");
        indent--;
        appendIndent(sb, indent);
        sb.AppendLine("}");
        sb.AppendLine();

        appendIndent(sb, indent);
        sb.AppendLine("/// <summary>");
        appendIndent(sb, indent);
        sb.AppendLine("/// Registers all compile-time discovered <see cref=\"global::kajarlabs.Framework.Testing.TestScene\"/> types into <paramref name=\"registry\"/>.");
        appendIndent(sb, indent);
        sb.AppendLine("/// </summary>");
        appendIndent(sb, indent);
        sb.AppendLine("public static void RegisterAll(global::kajarlabs.Framework.Testing.TestSceneRegistry registry)");
        appendIndent(sb, indent);
        sb.AppendLine("{");
        indent++;
        appendIndent(sb, indent);
        sb.AppendLine("global::System.ArgumentNullException.ThrowIfNull(registry);");

        foreach (var scene in scenes)
        {
            appendIndent(sb, indent);
            sb.Append("registry.Register(new global::kajarlabs.Framework.Testing.TestSceneDescriptor(");
            sb.Append(SymbolDisplay.FormatLiteral(scene.Name, quote: true));
            sb.Append(", ");
            sb.Append(SymbolDisplay.FormatLiteral(scene.Group, quote: true));
            sb.Append(", static () => new ");
            sb.Append(scene.FullyQualifiedTypeName);
            sb.Append("(), ");
            sb.Append(scene.Description is not null ? SymbolDisplay.FormatLiteral(scene.Description, quote: true) : "null");
            sb.AppendLine("));");
        }

        indent--;
        appendIndent(sb, indent);
        sb.AppendLine("}");

        while (indent > 0)
        {
            indent--;
            appendIndent(sb, indent);
            sb.AppendLine("}");
        }

        return sb.ToString();
    }

    private static bool derivesFrom(INamedTypeSymbol symbol, INamedTypeSymbol targetBase)
    {
        for (var current = symbol.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, targetBase))
                return true;
        }

        return false;
    }

    private static bool isAccessibleFromAssemblyRoot(INamedTypeSymbol typeSymbol)
    {
        for (var current = typeSymbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
                return false;
        }

        return true;
    }

    private static bool hasAccessibleParameterlessConstructor(INamedTypeSymbol typeSymbol)
    {
        foreach (var ctor in typeSymbol.InstanceConstructors)
        {
            if (ctor.Parameters.Length == 0
                && ctor.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal)
            {
                return true;
            }
        }

        return false;
    }

    private static bool isDeclaredPartial(INamedTypeSymbol typeSymbol, CancellationToken cancellationToken)
    {
        foreach (var syntaxRef in typeSymbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax(cancellationToken) is TypeDeclarationSyntax typeDecl)
            {
                foreach (var modifier in typeDecl.Modifiers)
                {
                    if (modifier.IsKind(SyntaxKind.PartialKeyword))
                        return true;
                }
            }
        }

        return false;
    }

    private static string getTypeKeyword(INamedTypeSymbol typeSymbol)
    {
        if (typeSymbol.IsRecord)
            return typeSymbol.TypeKind == TypeKind.Struct ? "record struct" : "record";

        return typeSymbol.TypeKind switch
        {
            TypeKind.Struct => "struct",
            TypeKind.Interface => "interface",
            _ => "class",
        };
    }

    private static string inferGroupFromNamespace(INamespaceSymbol? ns)
    {
        if (ns is null || ns.IsGlobalNamespace)
            return "General";

        return ns.Name;
    }

    private static string buildHintName(INamedTypeSymbol typeSymbol)
    {
        var parts = new Stack<string>();

        for (var current = typeSymbol; current is not null; current = current.ContainingType)
            parts.Push(current.MetadataName);

        var sb = new StringBuilder();

        if (typeSymbol.ContainingNamespace is { IsGlobalNamespace: false } ns)
        {
            sb.Append(ns.ToDisplayString());
            sb.Append('.');
        }

        while (parts.Count > 0)
        {
            sb.Append(parts.Pop());

            if (parts.Count > 0)
                sb.Append('.');
        }

        sb.Replace('`', '_');
        sb.Replace('<', '_');
        sb.Replace('>', '_');
        sb.Append(".TestSceneRegistry.g.cs");
        return sb.ToString();
    }

    private static Location? getTypeIdentifierLocation(INamedTypeSymbol typeSymbol, CancellationToken cancellationToken)
    {
        foreach (var syntaxRef in typeSymbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax(cancellationToken) is TypeDeclarationSyntax typeDecl)
                return typeDecl.Identifier.GetLocation();
        }

        return typeSymbol.Locations.Length > 0 ? typeSymbol.Locations[0] : null;
    }

    private static void appendIndent(StringBuilder sb, int indent)
    {
        for (var i = 0; i < indent; i++)
            sb.Append("    ");
    }

    private readonly struct EnclosingTypeEntry : IEquatable<EnclosingTypeEntry>
    {
        public EnclosingTypeEntry(string keyword, string name)
        {
            Keyword = keyword;
            Name = name;
        }

        public string Keyword { get; }

        public string Name { get; }

        public bool Equals(EnclosingTypeEntry other)
            => string.Equals(Keyword, other.Keyword, StringComparison.Ordinal)
               && string.Equals(Name, other.Name, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is EnclosingTypeEntry other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(Keyword);
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(Name);
                return hash;
            }
        }
    }

    private readonly struct RegistryTargetModel : IEquatable<RegistryTargetModel>
    {
        public RegistryTargetModel(
            string hintName,
            string? @namespace,
            EquatableArray<EnclosingTypeEntry> enclosingTypes,
            string typeName,
            string typeKeyword,
            bool isStatic,
            bool canGenerate,
            EquatableArray<DiagnosticData> diagnostics)
        {
            HintName = hintName;
            Namespace = @namespace;
            EnclosingTypes = enclosingTypes;
            TypeName = typeName;
            TypeKeyword = typeKeyword;
            IsStatic = isStatic;
            CanGenerate = canGenerate;
            Diagnostics = diagnostics;
        }

        public string HintName { get; }

        public string? Namespace { get; }

        public EquatableArray<EnclosingTypeEntry> EnclosingTypes { get; }

        public string TypeName { get; }

        public string TypeKeyword { get; }

        public bool IsStatic { get; }

        public bool CanGenerate { get; }

        public EquatableArray<DiagnosticData> Diagnostics { get; }

        public bool Equals(RegistryTargetModel other)
            => string.Equals(HintName, other.HintName, StringComparison.Ordinal)
               && string.Equals(Namespace, other.Namespace, StringComparison.Ordinal)
               && EnclosingTypes.Equals(other.EnclosingTypes)
               && string.Equals(TypeName, other.TypeName, StringComparison.Ordinal)
               && string.Equals(TypeKeyword, other.TypeKeyword, StringComparison.Ordinal)
               && IsStatic == other.IsStatic
               && CanGenerate == other.CanGenerate
               && Diagnostics.Equals(other.Diagnostics);

        public override bool Equals(object? obj) => obj is RegistryTargetModel other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(HintName);
                hash = (hash * 31) + (Namespace is not null ? StringComparer.Ordinal.GetHashCode(Namespace) : 0);
                hash = (hash * 31) + EnclosingTypes.GetHashCode();
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(TypeName);
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(TypeKeyword);
                hash = (hash * 31) + IsStatic.GetHashCode();
                hash = (hash * 31) + CanGenerate.GetHashCode();
                hash = (hash * 31) + Diagnostics.GetHashCode();
                return hash;
            }
        }
    }

    private readonly struct DiscoveredSceneModel : IEquatable<DiscoveredSceneModel>
    {
        public DiscoveredSceneModel(
            string fullyQualifiedTypeName,
            string name,
            string group,
            string? description)
        {
            FullyQualifiedTypeName = fullyQualifiedTypeName;
            Name = name;
            Group = group;
            Description = description;
        }

        public string FullyQualifiedTypeName { get; }

        public string Name { get; }

        public string Group { get; }

        public string? Description { get; }

        public bool Equals(DiscoveredSceneModel other)
            => string.Equals(FullyQualifiedTypeName, other.FullyQualifiedTypeName, StringComparison.Ordinal)
               && string.Equals(Name, other.Name, StringComparison.Ordinal)
               && string.Equals(Group, other.Group, StringComparison.Ordinal)
               && string.Equals(Description, other.Description, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is DiscoveredSceneModel other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(FullyQualifiedTypeName);
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(Name);
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(Group);
                hash = (hash * 31) + (Description is not null ? StringComparer.Ordinal.GetHashCode(Description) : 0);
                return hash;
            }
        }
    }
}
