using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Helpers for converting a <see cref="TestSceneRegistry"/> or sequence of <see cref="TestSceneDescriptor"/>s
/// into xUnit v3 <see cref="TheoryData{T}"/> rows.
/// </summary>
public static class TestSceneTheoryData
{
    /// <summary>
    /// Builds a <see cref="TheoryData{T}"/> containing every scene in <paramref name="registry"/>
    /// (optionally narrowed by <paramref name="filter"/>).
    /// </summary>
    public static TheoryData<TestSceneTheoryRow> FromRegistry(TestSceneRegistry registry, string? filter = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        if (string.IsNullOrWhiteSpace(filter))
            return FromDescriptors(registry.Scenes);

        var filtered = new List<TestSceneDescriptor>();
        registry.Filter(filter, filtered);
        return FromDescriptors(filtered);
    }

    /// <summary>
    /// Builds a <see cref="TheoryData{T}"/> from the supplied <paramref name="descriptors"/>.
    /// </summary>
    public static TheoryData<TestSceneTheoryRow> FromDescriptors(IEnumerable<TestSceneDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);

        var data = new TheoryData<TestSceneTheoryRow>();

        foreach (var descriptor in descriptors)
        {
            ArgumentNullException.ThrowIfNull(descriptor, nameof(descriptors));
            data.Add(new TestSceneTheoryRow(descriptor));
        }

        return data;
    }
}
