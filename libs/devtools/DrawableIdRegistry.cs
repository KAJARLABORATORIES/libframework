using System.Runtime.CompilerServices;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.DevTools;

/// <summary>
/// Assigns stable, collision-free, monotonically increasing IDs to live <see cref="Drawable"/> instances
/// without preventing garbage collection.
/// </summary>
internal sealed class DrawableIdRegistry
{
    private readonly ConditionalWeakTable<Drawable, BoxedId> ids = [];
    private long nextId;

    public long GetOrCreateId(Drawable drawable)
    {
        ArgumentNullException.ThrowIfNull(drawable);

        if (ids.TryGetValue(drawable, out var existing))
            return existing.Value;

        var assigned = ids.GetValue(drawable, createEntry);
        return assigned.Value;
    }

    private BoxedId createEntry(Drawable _) => new(Interlocked.Increment(ref nextId));

    private sealed class BoxedId(long value)
    {
        public long Value { get; } = value;
    }
}
