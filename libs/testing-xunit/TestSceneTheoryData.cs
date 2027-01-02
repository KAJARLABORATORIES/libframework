using Xunit;

namespace kajarlabs.Framework.Testing.Xunit;

/// <summary>
/// Helpers for converting a <see cref="TestSceneRegistry"/> or sequence of <see cref="TestSceneDescriptor"/>s
/// into xUnit v3 <see cref="TheoryData{T}"/> rows.
/// Scenes declaring <see cref="TestScenarioAttribute"/> methods expand into one row per scenario;
/// single-sequence scenes emit a single row.
/// </summary>
public static class TestSceneTheoryData
{
    /// <summary>
    /// Builds a <see cref="TheoryData{T}"/> containing every scene and scenario in <paramref name="registry"/>
    /// (optionally narrowed by <paramref name="filter"/>).
    /// </summary>
    public static TheoryData<TestSceneTheoryRow> FromRegistry(TestSceneRegistry registry, string? filter = null)
    {
        ArgumentNullException.ThrowIfNull(registry);

        if (string.IsNullOrWhiteSpace(filter))
            return FromDescriptors(registry.Scenes);

        var trimmed = filter.AsSpan().Trim();
        var filtered = new List<TestSceneDescriptor>();
        registry.Filter(filter, filtered);

        var data = new TheoryData<TestSceneTheoryRow>();

        for (var i = 0; i < filtered.Count; i++)
        {
            var descriptor = filtered[i];

            if (descriptor.Scenarios.Count == 0)
            {
                data.Add(new TestSceneTheoryRow(descriptor));
                continue;
            }

            var sceneMatches = descriptor.FullName.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || descriptor.Name.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                || descriptor.Group.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase);

            for (var j = 0; j < descriptor.Scenarios.Count; j++)
            {
                var scenario = descriptor.Scenarios[j];

                if (sceneMatches
                    || scenario.Name.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
                    || scenario.MethodName.AsSpan().Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    data.Add(new TestSceneTheoryRow(descriptor, scenario));
                }
            }
        }

        return data;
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

            if (descriptor.Scenarios.Count == 0)
            {
                data.Add(new TestSceneTheoryRow(descriptor));
                continue;
            }

            for (var i = 0; i < descriptor.Scenarios.Count; i++)
                data.Add(new TestSceneTheoryRow(descriptor, descriptor.Scenarios[i]));
        }

        return data;
    }
}
