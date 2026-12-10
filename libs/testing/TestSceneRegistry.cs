namespace kajarlabs.Framework.Testing;

/// <summary>
/// A deterministic, NativeAOT-safe collection of <see cref="TestSceneDescriptor"/> entries sorted by
/// <see cref="TestSceneDescriptor.Group"/> and <see cref="TestSceneDescriptor.Name"/>.
/// </summary>
public sealed class TestSceneRegistry
{
    private static readonly Comparison<TestSceneDescriptor> descriptor_comparison = compareDescriptors;

    private readonly List<TestSceneDescriptor> scenes = [];
    private bool sortDirty;

    /// <summary>
    /// Gets all registered scene descriptors sorted deterministically by group and name.
    /// </summary>
    public IReadOnlyList<TestSceneDescriptor> Scenes
    {
        get
        {
            ensureSorted();
            return scenes;
        }
    }

    /// <summary>
    /// Registers a concrete <typeparamref name="TScene"/> with an optional explicit name, group, and description.
    /// </summary>
    public TestSceneRegistry Register<TScene>(string? name = null, string? group = null, string? description = null)
        where TScene : TestScene, new()
    {
        var sceneType = typeof(TScene);
        var resolvedName = string.IsNullOrWhiteSpace(name) ? sceneType.Name : name;
        var resolvedGroup = group ?? inferGroupFromNamespace(sceneType.Namespace);

        return Register(new TestSceneDescriptor(resolvedName, resolvedGroup, static () => new TScene(), description));
    }

    /// <summary>
    /// Registers an explicit <see cref="TestSceneDescriptor"/>.
    /// </summary>
    public TestSceneRegistry Register(TestSceneDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        scenes.Add(descriptor);
        sortDirty = true;
        return this;
    }

    /// <summary>
    /// Populates <paramref name="destination"/> with all registered scenes matching <paramref name="query"/>
    /// case-insensitively on <see cref="TestSceneDescriptor.Name"/>, <see cref="TestSceneDescriptor.Group"/>,
    /// or <see cref="TestSceneDescriptor.FullName"/>.
    /// </summary>
    public void Filter(string? query, List<TestSceneDescriptor> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        ensureSorted();

        if (string.IsNullOrWhiteSpace(query))
        {
            destination.AddRange(scenes);
            return;
        }

        var trimmed = query.AsSpan().Trim();

        for (var i = 0; i < scenes.Count; i++)
        {
            var descriptor = scenes[i];

            if (descriptor.FullName.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || descriptor.Name.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || descriptor.Group.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                destination.Add(descriptor);
            }
        }
    }

    private void ensureSorted()
    {
        if (!sortDirty)
            return;

        scenes.Sort(descriptor_comparison);
        sortDirty = false;
    }

    private static int compareDescriptors(TestSceneDescriptor left, TestSceneDescriptor right)
    {
        var groupCmp = StringComparer.OrdinalIgnoreCase.Compare(left.Group, right.Group);

        if (groupCmp != 0)
            return groupCmp;

        groupCmp = StringComparer.Ordinal.Compare(left.Group, right.Group);

        if (groupCmp != 0)
            return groupCmp;

        var nameCmp = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
        return nameCmp != 0 ? nameCmp : StringComparer.Ordinal.Compare(left.Name, right.Name);
    }

    private static string inferGroupFromNamespace(string? ns)
    {
        if (string.IsNullOrWhiteSpace(ns))
            return "General";

        var lastDot = ns.LastIndexOf('.');
        return lastDot >= 0 && lastDot + 1 < ns.Length ? ns[(lastDot + 1)..] : ns;
    }
}
