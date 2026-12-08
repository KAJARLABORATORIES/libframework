using System.Numerics;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Scene;

/// <summary>
/// A <see cref="Drawable"/> that lays out and renders text using <see cref="TextBuilder"/> and a triple-buffered
/// <see cref="SpriteTextDrawNode"/>, supporting compile-time <see cref="IFontStore"/> dependency injection,
/// auto-sizing via <see cref="ComputeDrawSize"/>, multi-line wrapping, truncation, alignment, and drop shadows.
/// </summary>
public partial class SpriteText : Drawable
{
    private const string default_ellipsis = "…";

    private readonly TextBuilder textBuilder = new();

    [Resolved(CanBeNull = true)]
    private IFontStore? resolvedFontStore;

    private bool layoutDirty = true;
    private long layoutVersion;

    /// <summary>
    /// Gets or sets an explicit <see cref="IFontStore"/> overriding the store resolved via dependency injection.
    /// </summary>
    public IFontStore? FontStore
    {
        get => field;
        set
        {
            if (ReferenceEquals(field, value))
                return;

            field = value;
            invalidateLayout();
        }
    }

    /// <summary>
    /// Gets or sets the text string rendered by this drawable. <see langword="null"/> values are normalized to
    /// <see cref="string.Empty"/>.
    /// </summary>
    public string Text
    {
        get => field;
        set
        {
            var normalized = value ?? string.Empty;

            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            invalidateLayout();
        }
    } = string.Empty;

    /// <summary>
    /// Gets or sets the font face, size, and style used to render <see cref="Text"/>.
    /// </summary>
    public FontUsage Font
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    } = FontUsage.DEFAULT;

    /// <summary>
    /// Gets or sets a value indicating whether newlines and <see cref="MaxWidth"/> wrapping produce multiple lines.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllowMultiline
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    }

    /// <summary>
    /// Gets or sets the maximum horizontal width in local units before wrapping or truncating.
    /// Defaults to <see cref="float.PositiveInfinity"/>.
    /// </summary>
    public float MaxWidth
    {
        get => field;
        set
        {
            if (float.IsNaN(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "MaxWidth must be non-negative and not NaN.");

            if (field.Equals(value))
                return;

            field = value;
            invalidateLayout();
        }
    } = float.PositiveInfinity;

    /// <summary>
    /// Gets or sets the horizontal alignment applied to laid-out lines and within an explicitly sized width.
    /// Defaults to <see cref="TextAlignment.Left"/>.
    /// </summary>
    public TextAlignment TextAlignment
    {
        get => field;
        set
        {
            if (value is not (TextAlignment.Left or TextAlignment.Centre or TextAlignment.Right))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported text alignment.");

            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    } = TextAlignment.Left;

    /// <summary>
    /// Gets or sets a value indicating whether overflowing single-line text is truncated using
    /// <see cref="EllipsisString"/> when <see cref="MaxWidth"/> is finite. Defaults to <see langword="false"/>.
    /// </summary>
    public bool Truncate
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    }

    /// <summary>
    /// Gets or sets the ellipsis suffix appended when truncation occurs. Defaults to <c>"…"</c> (<c>U+2026</c>).
    /// </summary>
    public string EllipsisString
    {
        get => field;
        set
        {
            var normalized = value ?? string.Empty;

            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            invalidateLayout();
        }
    } = default_ellipsis;

    /// <summary>
    /// Gets or sets extra spacing in local units (<c>X</c> between characters, <c>Y</c> between lines).
    /// </summary>
    public Vector2 Spacing
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Spacing components must be finite.");

            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether vertical bounds use the font's full typographic line height
    /// (<see langword="true"/>) or tighten vertically to the visual ink bounds (<see langword="false"/>).
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool UseFullGlyphHeight
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            invalidateLayout();
        }
    } = true;

    /// <summary>
    /// Gets or sets a value indicating whether a drop shadow pass is rendered behind the text glyphs.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool Shadow
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    }

    /// <summary>
    /// Gets or sets the drop shadow tint color (its alpha is multiplied by the inherited draw alpha).
    /// Defaults to semi-transparent black (<c>(0, 0, 0, 0.5)</c>).
    /// </summary>
    public Color4 ShadowColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    } = new(0f, 0f, 0f, 0.5f);

    /// <summary>
    /// Gets or sets the drop shadow offset in local coordinate units. Defaults to <c>(0, 1)</c>.
    /// </summary>
    public Vector2 ShadowOffset
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                throw new ArgumentOutOfRangeException(nameof(value), value, "ShadowOffset components must be finite.");

            if (field == value)
                return;

            field = value;
            Invalidate(Invalidation.DrawNode);
        }
    } = new(0f, 1f);

    /// <summary>
    /// Gets the laid-out text bounds in local units.
    /// </summary>
    public Vector2 TextBounds
    {
        get
        {
            ensureLayout();
            return textBuilder.Bounds;
        }
    }

    /// <summary>
    /// Gets the number of laid-out text lines.
    /// </summary>
    public int LineCount
    {
        get
        {
            ensureLayout();
            return textBuilder.LineCount;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the current text layout was truncated.
    /// </summary>
    public bool IsTruncated
    {
        get
        {
            ensureLayout();
            return textBuilder.IsTruncated;
        }
    }

    /// <summary>
    /// Gets the scaled typographic line height of the resolved font.
    /// </summary>
    public float LineHeight
    {
        get
        {
            ensureLayout();
            return textBuilder.LineHeight;
        }
    }

    /// <summary>
    /// Returns the local horizontal caret X position for UTF-16 <paramref name="charIndex"/>,
    /// accounting for <see cref="TextAlignment"/> within <see cref="Drawable.DrawSize"/>.
    /// </summary>
    public float GetCaretX(int charIndex)
    {
        ensureLayout();
        return getHorizontalBlockOffset() + textBuilder.GetCaretX(charIndex);
    }

    /// <summary>
    /// Hit-tests <paramref name="localX"/> against this <see cref="SpriteText"/> and returns the nearest
    /// <see cref="System.Text.Rune"/>-aligned UTF-16 character index.
    /// </summary>
    public int GetCharIndexAtX(float localX)
    {
        ensureLayout();
        return textBuilder.GetCharIndexAtX(localX - getHorizontalBlockOffset());
    }

    private float getHorizontalBlockOffset()
    {
        var drawWidth = DrawSize.X;
        var boundsWidth = textBuilder.Bounds.X;

        return TextAlignment switch
        {
            TextAlignment.Centre when drawWidth > boundsWidth => (drawWidth - boundsWidth) * 0.5f,
            TextAlignment.Right when drawWidth > boundsWidth => drawWidth - boundsWidth,
            _ => 0f,
        };
    }

    internal int LayoutComputationCount { get; private set; }

    internal ReadOnlySpan<TextBuilderGlyph> EnsureLayoutForDrawNode(out long version, out Vector2 bounds)
    {
        ensureLayout();
        version = layoutVersion;
        bounds = textBuilder.Bounds;
        return textBuilder.Glyphs;
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        if (FontStore is null && resolvedFontStore is not null)
            invalidateLayout();
    }

    /// <inheritdoc />
    protected override DrawNode? CreateDrawNode() => new SpriteTextDrawNode(this);

    /// <summary>
    /// Computes the resolved local size in parent units, defaulting non-relative axes with <c>0</c> size
    /// to the laid-out text bounds.
    /// </summary>
    protected override Vector2 ComputeDrawSize()
    {
        var baseDrawSize = base.ComputeDrawSize();
        ensureLayout();
        var bounds = textBuilder.Bounds;

        return new Vector2(
            !RelativeSizeAxes.HasFlag(Axes.X) && Size.X == 0f ? bounds.X : baseDrawSize.X,
            !RelativeSizeAxes.HasFlag(Axes.Y) && Size.Y == 0f ? bounds.Y : baseDrawSize.Y);
    }

    private void ensureLayout()
    {
        if (!layoutDirty)
            return;

        textBuilder.FontStore = FontStore ?? resolvedFontStore;
        textBuilder.Font = Font;
        textBuilder.AllowMultiline = AllowMultiline;
        textBuilder.MaxWidth = MaxWidth;
        textBuilder.Alignment = TextAlignment;
        textBuilder.Truncate = Truncate;
        textBuilder.EllipsisString = EllipsisString;
        textBuilder.Spacing = Spacing;
        textBuilder.UseFullGlyphHeight = UseFullGlyphHeight;

        textBuilder.Build(Text.AsSpan());

        layoutDirty = false;
        layoutVersion++;
        LayoutComputationCount++;
    }

    private void invalidateLayout()
    {
        layoutDirty = true;

        var invalidation = Invalidation.DrawNode;
        var autoWidth = !RelativeSizeAxes.HasFlag(Axes.X) && Size.X == 0f;
        var autoHeight = !RelativeSizeAxes.HasFlag(Axes.Y) && Size.Y == 0f;

        if (autoWidth || autoHeight)
            invalidation |= Invalidation.Geometry | Invalidation.Layout | Invalidation.DrawInfo | Invalidation.MiscGeometry;

        Invalidate(invalidation);
    }
}
