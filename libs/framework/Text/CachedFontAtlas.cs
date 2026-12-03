using System.Text;
using kajarlabs.Framework.Graphics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Cache-owned wrapper around an <see cref="IFontAtlas"/> whose public <see cref="Dispose"/> is a safe no-op and
/// whose resolved glyph textures are protected via cached <see cref="CachedTexture"/> instances.
/// </summary>
internal sealed class CachedFontAtlas : IFontAtlas
{
    private readonly bool ownsUnderlying;
    private readonly Lock wrapLock = new();
    private CachedTexture? pageZeroTexture;
    private List<CachedTexture?>? multiPageTextures;
    private int released;

    public CachedFontAtlas(IFontAtlas underlying, bool ownsUnderlying)
    {
        ArgumentNullException.ThrowIfNull(underlying);

        Underlying = underlying;
        this.ownsUnderlying = ownsUnderlying && underlying is not CachedFontAtlas;
    }

    public GlyphAtlasKind Kind => Underlying.Kind;

    public FontMetrics Metrics => Underlying.Metrics;

    internal IFontAtlas Underlying { get; }

    public bool TryGetGlyph(Rune codepoint, float fontSize, out ResolvedGlyph glyph)
    {
        if (!Underlying.TryGetGlyph(codepoint, fontSize, out var raw))
        {
            glyph = default;
            return false;
        }

        glyph = wrapGlyph(in raw);
        return true;
    }

    public bool TryGetFallbackGlyph(float fontSize, out ResolvedGlyph glyph)
    {
        if (!Underlying.TryGetFallbackGlyph(fontSize, out var raw))
        {
            glyph = default;
            return false;
        }

        glyph = wrapGlyph(in raw);
        return true;
    }

    public float GetKerning(Rune left, Rune right) => Underlying.GetKerning(left, right);

    public void Dispose()
    {
        // Shared cached atlases are owned by FontCache; caller disposal is an intentional no-op.
    }

    internal void ReleaseIfOwned()
    {
        if (Interlocked.Exchange(ref released, 1) != 0)
            return;

        if (ownsUnderlying)
            Underlying.Dispose();
    }

    private ResolvedGlyph wrapGlyph(in ResolvedGlyph raw)
    {
        if (raw.Texture is null)
            return raw;

        var protectedTexture = wrapTexture(raw.Texture, raw.Metrics.PageIndex);
        return new ResolvedGlyph(raw.Metrics, protectedTexture, raw.Kind, raw.MsdfParameters);
    }

    private ITexture wrapTexture(ITexture texture, int pageIndex)
    {
        if (texture is CachedTexture)
            return texture;

        if (pageIndex == 0)
        {
            var existing = Volatile.Read(ref pageZeroTexture);

            if (existing is not null && ReferenceEquals(existing.Underlying, texture))
                return existing;

            lock (wrapLock)
            {
                existing = pageZeroTexture;

                if (existing is not null && ReferenceEquals(existing.Underlying, texture))
                    return existing;

                var created = new CachedTexture(texture);
                Volatile.Write(ref pageZeroTexture, created);
                return created;
            }
        }

        lock (wrapLock)
        {
            multiPageTextures ??= new List<CachedTexture?>(pageIndex + 1);

            while (multiPageTextures.Count <= pageIndex)
                multiPageTextures.Add(null);

            var existing = multiPageTextures[pageIndex];

            if (existing is not null && ReferenceEquals(existing.Underlying, texture))
                return existing;

            var created = new CachedTexture(texture);
            multiPageTextures[pageIndex] = created;
            return created;
        }
    }
}
