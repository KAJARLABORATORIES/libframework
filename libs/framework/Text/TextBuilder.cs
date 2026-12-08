using System.Buffers;
using System.Numerics;
using System.Text;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Performs <see cref="Rune"/>-safe, reusable, zero-steady-state-allocation text layout from an
/// <see cref="IFontStore"/>, supporting pairwise kerning, fixed-width advance, character and line spacing,
/// multi-line wrapping with character-break fallback, horizontal alignment, and ellipsis truncation.
/// </summary>
public sealed class TextBuilder
{
    private const string default_ellipsis = "…";
    private const float fallback_fixed_width_em = 0.6f;

    private TextBuilderGlyph[] glyphBuffer = [];
    private int glyphCount;
    private LineRecord[] lineBuffer = [];
    private PlacedRuneRecord[] singleLineHistory = [];
    private int singleLineHistoryCount;
    private CaretSlot[] caretSlotBuffer = [];
    private int caretSlotCount;
    private int firstLineCaretSlotCount;
    private int lastSourceLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextBuilder"/> class.
    /// </summary>
    /// <param name="fontStore">Optional font store used to resolve font atlases, glyphs, and kerning.</param>
    public TextBuilder(IFontStore? fontStore = null)
    {
        FontStore = fontStore;
    }

    /// <summary>
    /// Gets or sets the font store used during <see cref="Build"/>.
    /// </summary>
    public IFontStore? FontStore { get; set; }

    /// <summary>
    /// Gets or sets the font face, size, and style used during <see cref="Build"/>.
    /// </summary>
    public FontUsage Font { get; set; } = FontUsage.DEFAULT;

    /// <summary>
    /// Gets or sets a value indicating whether explicit newlines (<c>\n</c>, <c>\r\n</c>) and
    /// <see cref="MaxWidth"/> wrapping produce multiple lines. Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllowMultiline { get; set; }

    /// <summary>
    /// Gets or sets the maximum horizontal width in local units before wrapping (when <see cref="AllowMultiline"/>
    /// is <see langword="true"/>) or truncating (when <see cref="Truncate"/> is <see langword="true"/>).
    /// Defaults to <see cref="float.PositiveInfinity"/>.
    /// </summary>
    public float MaxWidth
    {
        get => field;
        set
        {
            if (float.IsNaN(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "MaxWidth must be non-negative and not NaN.");

            field = value;
        }
    } = float.PositiveInfinity;

    /// <summary>
    /// Gets or sets the horizontal alignment applied to laid-out lines. Defaults to <see cref="TextAlignment.Left"/>.
    /// </summary>
    public TextAlignment Alignment
    {
        get => field;
        set
        {
            if (value is not (TextAlignment.Left or TextAlignment.Centre or TextAlignment.Right))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported text alignment.");

            field = value;
        }
    } = TextAlignment.Left;

    /// <summary>
    /// Gets or sets a value indicating whether overflowing single-line text is truncated with
    /// <see cref="EllipsisString"/> when <see cref="MaxWidth"/> is finite. Defaults to <see langword="false"/>.
    /// </summary>
    public bool Truncate { get; set; }

    /// <summary>
    /// Gets or sets the ellipsis suffix appended when truncation occurs. Defaults to <c>"…"</c> (<c>U+2026</c>).
    /// </summary>
    public string EllipsisString
    {
        get => field;
        set => field = value ?? string.Empty;
    } = default_ellipsis;

    /// <summary>
    /// Gets or sets extra spacing in local units (<c>X</c> between adjacent characters, <c>Y</c> between lines).
    /// </summary>
    public Vector2 Spacing
    {
        get => field;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Spacing components must be finite.");

            field = value;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether vertical bounds use the font's full typographic line height
    /// (<see langword="true"/>) or tighten vertically to the visual ink bounds of emitted glyphs (<see langword="false"/>).
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool UseFullGlyphHeight { get; set; } = true;

    /// <summary>
    /// Gets the positioned visual glyphs produced by the most recent <see cref="Build"/> call.
    /// </summary>
    public ReadOnlySpan<TextBuilderGlyph> Glyphs => glyphBuffer.AsSpan(0, glyphCount);

    /// <summary>
    /// Gets the total bounding size of the laid-out text in local units.
    /// </summary>
    public Vector2 Bounds { get; private set; }

    /// <summary>
    /// Gets the number of lines produced by the most recent <see cref="Build"/> call.
    /// </summary>
    public int LineCount { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the most recent <see cref="Build"/> call truncated the input text.
    /// </summary>
    public bool IsTruncated { get; private set; }

    /// <summary>
    /// Gets the scaled typographic line height of the resolved font from the most recent <see cref="Build"/> call,
    /// or <c>0</c> when no font store or atlas was available.
    /// </summary>
    public float LineHeight { get; private set; }

    /// <summary>
    /// Resets layout output state while retaining internal backing buffers for reuse without reallocating.
    /// </summary>
    public void Reset()
    {
        glyphCount = 0;
        LineCount = 0;
        singleLineHistoryCount = 0;
        caretSlotCount = 0;
        firstLineCaretSlotCount = 0;
        lastSourceLength = 0;
        Bounds = Vector2.Zero;
        LineHeight = 0f;
        IsTruncated = false;
    }

    /// <summary>
    /// Lays out <paramref name="text"/> according to the current configuration, populating <see cref="Glyphs"/>,
    /// <see cref="Bounds"/>, <see cref="LineCount"/>, <see cref="LineHeight"/>, and <see cref="IsTruncated"/>.
    /// </summary>
    public void Build(ReadOnlySpan<char> text)
    {
        Reset();

        var store = FontStore;

        if (store is null)
            return;

        var font = Font;
        var primaryAtlas = store.GetAtlas(font);

        if (primaryAtlas is null)
            return;

        var fontSize = font.Size;
        var ascender = primaryAtlas.Metrics.Ascender * fontSize;
        var lineHeight = primaryAtlas.Metrics.LineHeight * fontSize;
        LineHeight = lineHeight;

        if (text.IsEmpty)
            return;

        lastSourceLength = text.Length;
        var lineStepY = MathF.Max(0f, lineHeight + Spacing.Y);
        var fixedAdvance = font.FixedWidth ? computeFixedAdvance(store, font, fontSize) : 0f;

        if (AllowMultiline)
            buildMultiline(text, store, font, fontSize, ascender, lineStepY, fixedAdvance);
        else
            buildSingleLine(text, store, font, fontSize, ascender, fixedAdvance);

        finalizeLayout(lineHeight, lineStepY);
    }

    /// <summary>
    /// Returns the horizontal caret X coordinate (in layout coordinates) corresponding to UTF-16 <paramref name="charIndex"/>
    /// in the most recently built text. Indices inside surrogate pairs snap safely to a <see cref="Rune"/> boundary.
    /// </summary>
    public float GetCaretX(int charIndex)
    {
        if (charIndex <= 0 || caretSlotCount == 0)
            return 0f;

        if (charIndex >= lastSourceLength)
            return caretSlotBuffer[caretSlotCount - 1].EndX;

        var lo = 0;
        var hi = caretSlotCount - 1;

        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            ref readonly var slot = ref caretSlotBuffer[mid];

            if (charIndex < slot.CharStart)
            {
                hi = mid - 1;
            }
            else if (charIndex > slot.CharEnd)
            {
                lo = mid + 1;
            }
            else if (charIndex == slot.CharEnd)
            {
                return slot.EndX;
            }
            else
            {
                return mid > 0 && caretSlotBuffer[mid - 1].CharEnd == charIndex && caretSlotBuffer[mid - 1].LineIndex == slot.LineIndex
                    ? caretSlotBuffer[mid - 1].EndX
                    : slot.StartX;
            }
        }

        return hi >= 0 ? caretSlotBuffer[hi].EndX : 0f;
    }

    /// <summary>
    /// Hit-tests <paramref name="localX"/> against the first line of the most recently built text and returns the nearest
    /// <see cref="Rune"/>-aligned UTF-16 character index.
    /// </summary>
    public int GetCharIndexAtX(float localX)
    {
        var count = AllowMultiline ? firstLineCaretSlotCount : caretSlotCount;

        if (count == 0)
            return 0;

        if (localX <= caretSlotBuffer[0].StartX)
            return caretSlotBuffer[0].CharStart;

        if (localX >= caretSlotBuffer[count - 1].EndX)
            return caretSlotBuffer[count - 1].CharEnd;

        var lo = 0;
        var hi = count - 1;

        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            ref readonly var slot = ref caretSlotBuffer[mid];

            if (localX < slot.StartX)
            {
                hi = mid - 1;
            }
            else if (localX > slot.EndX)
            {
                lo = mid + 1;
            }
            else
            {
                var midpoint = (slot.StartX + slot.EndX) * 0.5f;
                return localX < midpoint ? slot.CharStart : slot.CharEnd;
            }
        }

        if (hi >= 0 && lo < count)
        {
            var gapMid = (caretSlotBuffer[hi].EndX + caretSlotBuffer[lo].StartX) * 0.5f;
            return localX < gapMid ? caretSlotBuffer[hi].CharEnd : caretSlotBuffer[lo].CharStart;
        }

        return lo < count ? caretSlotBuffer[lo].CharStart : caretSlotBuffer[count - 1].CharEnd;
    }

    private void buildSingleLine(
        ReadOnlySpan<char> text,
        IFontStore store,
        FontUsage font,
        float fontSize,
        float ascender,
        float fixedAdvance)
    {
        var shouldTruncate = Truncate && float.IsFinite(MaxWidth);
        var maxWidth = MaxWidth;
        var spacingX = Spacing.X;
        var penX = 0f;
        var lineWidth = 0f;
        var hasPrevious = false;
        var previousRune = default(Rune);

        var charIndex = 0;

        while (charIndex < text.Length)
        {
            var runeStart = charIndex;
            var rune = decodeNextRune(text, ref charIndex);
            var runeEnd = charIndex;

            if (rune.Value is '\r' or '\n')
            {
                hasPrevious = false;
                continue;
            }

            if (!store.TryGetGlyph(font, rune, out var resolved))
            {
                appendCaretSlot(runeStart, runeEnd, penX, penX, lineIndex: 0);
                continue;
            }

            var kerning = hasPrevious && !font.FixedWidth ? store.GetKerning(font, previousRune, rune) * fontSize : 0f;
            var advanceBefore = hasPrevious ? spacingX + kerning : 0f;
            var glyphOriginX = penX + advanceBefore;
            var advance = font.FixedWidth ? fixedAdvance : resolved.Metrics.XAdvance * fontSize;
            var glyphOffsetX = font.FixedWidth ? (fixedAdvance - (resolved.Metrics.XAdvance * fontSize)) * 0.5f : 0f;
            var nextPenX = glyphOriginX + advance;
            var visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                ? glyphOriginX + glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                : nextPenX;
            var candidateWidth = MathF.Max(lineWidth, MathF.Max(nextPenX, visualRight));

            if (shouldTruncate && candidateWidth > maxWidth)
            {
                IsTruncated = true;
                applySingleLineTruncation(store, font, fontSize, ascender, fixedAdvance, maxWidth, runeStart, out lineWidth);
                firstLineCaretSlotCount = caretSlotCount;
                addLine(0, glyphCount, lineWidth);
                return;
            }

            emitVisualGlyph(in resolved, glyphOriginX + glyphOffsetX, ascender, fontSize, runeStart, lineIndex: 0);
            appendCaretSlot(runeStart, runeEnd, glyphOriginX, nextPenX, lineIndex: 0);

            penX = nextPenX;
            lineWidth = candidateWidth;
            hasPrevious = true;
            previousRune = rune;

            if (shouldTruncate)
                appendSingleLineHistory(glyphCount, caretSlotCount, penX, lineWidth, rune);
        }

        firstLineCaretSlotCount = caretSlotCount;
        addLine(0, glyphCount, lineWidth);
    }

    private void applySingleLineTruncation(
        IFontStore store,
        FontUsage font,
        float fontSize,
        float ascender,
        float fixedAdvance,
        float maxWidth,
        int fallbackSourceCharIndex,
        out float finalLineWidth)
    {
        var ellipsis = EllipsisString.AsSpan();
        var spacingX = Spacing.X;
        var ellipsisWidth = measureSingleLineWidth(ellipsis, store, font, fontSize, fixedAdvance, out var firstEllipsisRune, out var hasEllipsisRune);

        var keepCount = singleLineHistoryCount;

        while (keepCount > 0)
        {
            ref readonly var lastKept = ref singleLineHistory[keepCount - 1];
            var joinAdvance = 0f;

            if (hasEllipsisRune)
            {
                var kerning = !font.FixedWidth ? store.GetKerning(font, lastKept.Rune, firstEllipsisRune) * fontSize : 0f;
                joinAdvance = spacingX + kerning;
            }

            var totalWithEllipsis = MathF.Max(lastKept.LineWidth, lastKept.PenX + joinAdvance + ellipsisWidth);

            if (totalWithEllipsis <= maxWidth)
                break;

            keepCount--;
        }

        float penX;
        float lineWidth;
        bool hasPrevious;
        Rune previousRune;

        if (keepCount > 0)
        {
            ref readonly var kept = ref singleLineHistory[keepCount - 1];
            glyphCount = kept.GlyphEndIndex;
            caretSlotCount = kept.CaretSlotEndIndex;
            penX = kept.PenX;
            lineWidth = kept.LineWidth;
            hasPrevious = true;
            previousRune = kept.Rune;
        }
        else
        {
            glyphCount = 0;
            caretSlotCount = 0;
            penX = 0f;
            lineWidth = 0f;
            hasPrevious = false;
            previousRune = default;
        }

        var ellipsisCharIndex = 0;

        while (ellipsisCharIndex < ellipsis.Length)
        {
            var rune = decodeNextRune(ellipsis, ref ellipsisCharIndex);

            if (rune.Value is '\r' or '\n')
                continue;

            if (!store.TryGetGlyph(font, rune, out var resolved))
                continue;

            var kerning = hasPrevious && !font.FixedWidth ? store.GetKerning(font, previousRune, rune) * fontSize : 0f;
            var glyphOriginX = hasPrevious ? penX + spacingX + kerning : penX;
            var advance = font.FixedWidth ? fixedAdvance : resolved.Metrics.XAdvance * fontSize;
            var glyphOffsetX = font.FixedWidth ? (fixedAdvance - (resolved.Metrics.XAdvance * fontSize)) * 0.5f : 0f;
            var nextPenX = glyphOriginX + advance;
            var visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                ? glyphOriginX + glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                : nextPenX;
            var candidateWidth = MathF.Max(lineWidth, MathF.Max(nextPenX, visualRight));

            if (candidateWidth > maxWidth)
                break;

            emitVisualGlyph(in resolved, glyphOriginX + glyphOffsetX, ascender, fontSize, fallbackSourceCharIndex, lineIndex: 0);
            penX = nextPenX;
            lineWidth = candidateWidth;
            hasPrevious = true;
            previousRune = rune;
        }

        finalLineWidth = lineWidth;
    }

    private void buildMultiline(
        ReadOnlySpan<char> text,
        IFontStore store,
        FontUsage font,
        float fontSize,
        float ascender,
        float lineStepY,
        float fixedAdvance)
    {
        var wrapEnabled = float.IsFinite(MaxWidth);
        var maxWidth = MaxWidth;
        var spacingX = Spacing.X;

        var currentLineIndex = 0;
        var lineStartGlyphIndex = 0;
        var penX = 0f;
        var lineNonWsWidth = 0f;
        var lineFullWidth = 0f;
        var hasPrevious = false;
        var previousRune = default(Rune);

        var inWord = false;
        var wordStartGlyphIndex = 0;
        var wordStartSlotIndex = 0;
        var wordStartPenX = 0f;
        var lineWidthBeforeWord = 0f;
        var hasContentBeforeWord = false;

        var charIndex = 0;

        while (charIndex < text.Length)
        {
            var runeStart = charIndex;
            var rune = decodeNextRune(text, ref charIndex);
            var runeEnd = charIndex;

            if (rune.Value is '\r' or '\n')
            {
                if (rune.Value == '\r' && charIndex < text.Length && text[charIndex] == '\n')
                    charIndex++;

                if (currentLineIndex == 0)
                    firstLineCaretSlotCount = caretSlotCount;

                addLine(lineStartGlyphIndex, glyphCount - lineStartGlyphIndex, lineFullWidth);

                currentLineIndex++;
                lineStartGlyphIndex = glyphCount;
                penX = 0f;
                lineNonWsWidth = 0f;
                lineFullWidth = 0f;
                hasPrevious = false;
                inWord = false;
                wordStartGlyphIndex = glyphCount;
                wordStartSlotIndex = caretSlotCount;
                wordStartPenX = 0f;
                lineWidthBeforeWord = 0f;
                hasContentBeforeWord = false;
                continue;
            }

            if (!store.TryGetGlyph(font, rune, out var resolved))
            {
                appendCaretSlot(runeStart, runeEnd, penX, penX, currentLineIndex);
                continue;
            }

            var isWhitespace = Rune.IsWhiteSpace(rune);
            var kerning = hasPrevious && !font.FixedWidth ? store.GetKerning(font, previousRune, rune) * fontSize : 0f;
            var glyphOriginX = hasPrevious ? penX + spacingX + kerning : 0f;
            var advance = font.FixedWidth ? fixedAdvance : resolved.Metrics.XAdvance * fontSize;
            var glyphOffsetX = font.FixedWidth ? (fixedAdvance - (resolved.Metrics.XAdvance * fontSize)) * 0.5f : 0f;
            var nextPenX = glyphOriginX + advance;
            var visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                ? glyphOriginX + glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                : nextPenX;

            if (isWhitespace)
            {
                inWord = false;
                appendCaretSlot(runeStart, runeEnd, glyphOriginX, nextPenX, currentLineIndex);
                penX = nextPenX;
                lineFullWidth = MathF.Max(lineFullWidth, penX);
                hasPrevious = true;
                previousRune = rune;
                continue;
            }

            if (!inWord)
            {
                inWord = true;
                wordStartGlyphIndex = glyphCount;
                wordStartSlotIndex = caretSlotCount;
                wordStartPenX = glyphOriginX;
                lineWidthBeforeWord = lineNonWsWidth;
                hasContentBeforeWord = hasPrevious;
            }

            var candidateExtent = MathF.Max(nextPenX, visualRight);

            if (wrapEnabled && candidateExtent > maxWidth)
            {
                if (hasContentBeforeWord)
                {
                    var wrappedGlyphStart = wordStartGlyphIndex;

                    if (currentLineIndex == 0)
                        firstLineCaretSlotCount = wordStartSlotIndex;

                    addLine(lineStartGlyphIndex, wrappedGlyphStart - lineStartGlyphIndex, lineWidthBeforeWord);

                    currentLineIndex++;
                    lineStartGlyphIndex = wrappedGlyphStart;
                    hasContentBeforeWord = false;
                    lineWidthBeforeWord = 0f;

                    if (wrappedGlyphStart < glyphCount || wordStartSlotIndex < caretSlotCount)
                    {
                        var shiftX = -wordStartPenX;

                        for (var i = wrappedGlyphStart; i < glyphCount; i++)
                            glyphBuffer[i] = glyphBuffer[i].WithOffset(shiftX, lineStepY, currentLineIndex);

                        for (var i = wordStartSlotIndex; i < caretSlotCount; i++)
                            caretSlotBuffer[i] = caretSlotBuffer[i].WithOffset(shiftX, currentLineIndex);

                        penX -= wordStartPenX;
                        lineNonWsWidth = MathF.Max(0f, lineNonWsWidth - wordStartPenX);
                        lineFullWidth = lineNonWsWidth;
                        wordStartPenX = 0f;

                        kerning = !font.FixedWidth ? store.GetKerning(font, previousRune, rune) * fontSize : 0f;
                        glyphOriginX = penX + spacingX + kerning;
                        nextPenX = glyphOriginX + advance;
                        visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                            ? glyphOriginX + glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                            : nextPenX;
                        candidateExtent = MathF.Max(nextPenX, visualRight);
                    }
                    else
                    {
                        lineNonWsWidth = 0f;
                        lineFullWidth = 0f;
                        wordStartPenX = 0f;
                        hasPrevious = false;
                        glyphOriginX = 0f;
                        nextPenX = advance;
                        visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                            ? glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                            : nextPenX;
                        candidateExtent = MathF.Max(nextPenX, visualRight);
                    }
                }

                // Character-break fallback when a single token still exceeds MaxWidth after starting a fresh line.
                if (candidateExtent > maxWidth && hasPrevious)
                {
                    if (currentLineIndex == 0)
                        firstLineCaretSlotCount = caretSlotCount;

                    addLine(lineStartGlyphIndex, glyphCount - lineStartGlyphIndex, lineNonWsWidth);

                    currentLineIndex++;
                    lineStartGlyphIndex = glyphCount;
                    wordStartGlyphIndex = glyphCount;
                    wordStartSlotIndex = caretSlotCount;
                    wordStartPenX = 0f;
                    lineWidthBeforeWord = 0f;
                    hasContentBeforeWord = false;
                    lineNonWsWidth = 0f;
                    lineFullWidth = 0f;

                    glyphOriginX = 0f;
                    nextPenX = advance;
                    visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                        ? glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                        : nextPenX;
                    candidateExtent = MathF.Max(nextPenX, visualRight);
                }
            }

            var baselineY = (currentLineIndex * lineStepY) + ascender;
            emitVisualGlyph(in resolved, glyphOriginX + glyphOffsetX, baselineY, fontSize, runeStart, currentLineIndex);
            appendCaretSlot(runeStart, runeEnd, glyphOriginX, nextPenX, currentLineIndex);

            penX = nextPenX;
            lineNonWsWidth = MathF.Max(lineNonWsWidth, candidateExtent);
            lineFullWidth = MathF.Max(lineFullWidth, lineNonWsWidth);
            hasPrevious = true;
            previousRune = rune;
        }

        if (currentLineIndex == 0)
            firstLineCaretSlotCount = caretSlotCount;

        addLine(lineStartGlyphIndex, glyphCount - lineStartGlyphIndex, lineFullWidth);
    }

    private void finalizeLayout(float lineHeight, float lineStepY)
    {
        var maxLineWidth = 0f;

        for (var i = 0; i < LineCount; i++)
        {
            if (lineBuffer[i].Width > maxLineWidth)
                maxLineWidth = lineBuffer[i].Width;
        }

        if (Alignment != TextAlignment.Left)
        {
            var alignFactor = Alignment == TextAlignment.Centre ? 0.5f : 1f;

            for (var i = 0; i < LineCount; i++)
            {
                ref readonly var line = ref lineBuffer[i];
                var offsetX = (maxLineWidth - line.Width) * alignFactor;

                if (offsetX == 0f)
                    continue;

                if (line.GlyphCount > 0)
                {
                    var end = line.StartGlyphIndex + line.GlyphCount;

                    for (var g = line.StartGlyphIndex; g < end; g++)
                        glyphBuffer[g] = glyphBuffer[g].WithOffset(offsetX, 0f, glyphBuffer[g].LineIndex);
                }
            }

            for (var s = 0; s < caretSlotCount; s++)
            {
                var lineIndex = caretSlotBuffer[s].LineIndex;

                if (lineIndex < LineCount)
                {
                    var offsetX = (maxLineWidth - lineBuffer[lineIndex].Width) * alignFactor;

                    if (offsetX != 0f)
                        caretSlotBuffer[s] = caretSlotBuffer[s].WithOffset(offsetX, lineIndex);
                }
            }
        }

        float totalHeight;

        if (UseFullGlyphHeight)
        {
            totalHeight = LineCount == 0 ? 0f : lineHeight + ((LineCount - 1) * lineStepY);
        }
        else if (glyphCount > 0)
        {
            var minY = float.PositiveInfinity;
            var maxBottom = float.NegativeInfinity;

            for (var i = 0; i < glyphCount; i++)
            {
                var rect = glyphBuffer[i].DrawRectangle;

                if (rect.Top < minY)
                    minY = rect.Top;

                if (rect.Bottom > maxBottom)
                    maxBottom = rect.Bottom;
            }

            if (minY != 0f)
            {
                for (var i = 0; i < glyphCount; i++)
                    glyphBuffer[i] = glyphBuffer[i].WithOffset(0f, -minY, glyphBuffer[i].LineIndex);
            }

            totalHeight = MathF.Max(0f, maxBottom - minY);
        }
        else
        {
            totalHeight = 0f;
        }

        Bounds = new Vector2(maxLineWidth, totalHeight);
    }

    private float measureSingleLineWidth(
        ReadOnlySpan<char> text,
        IFontStore store,
        FontUsage font,
        float fontSize,
        float fixedAdvance,
        out Rune firstRune,
        out bool hasFirstRune)
    {
        var spacingX = Spacing.X;
        var penX = 0f;
        var width = 0f;
        var hasPrevious = false;
        var previousRune = default(Rune);
        firstRune = default;
        hasFirstRune = false;

        var charIndex = 0;

        while (charIndex < text.Length)
        {
            var rune = decodeNextRune(text, ref charIndex);

            if (rune.Value is '\r' or '\n')
                continue;

            if (!store.TryGetGlyph(font, rune, out var resolved))
                continue;

            if (!hasFirstRune)
            {
                firstRune = rune;
                hasFirstRune = true;
            }

            var kerning = hasPrevious && !font.FixedWidth ? store.GetKerning(font, previousRune, rune) * fontSize : 0f;
            var glyphOriginX = hasPrevious ? penX + spacingX + kerning : 0f;
            var advance = font.FixedWidth ? fixedAdvance : resolved.Metrics.XAdvance * fontSize;
            var glyphOffsetX = font.FixedWidth ? (fixedAdvance - (resolved.Metrics.XAdvance * fontSize)) * 0.5f : 0f;
            var nextPenX = glyphOriginX + advance;
            var visualRight = resolved.Texture is not null && resolved.Metrics.HasVisualBounds
                ? glyphOriginX + glyphOffsetX + ((resolved.Metrics.Offset.X + resolved.Metrics.Size.X) * fontSize)
                : nextPenX;

            penX = nextPenX;
            width = MathF.Max(width, MathF.Max(nextPenX, visualRight));
            hasPrevious = true;
            previousRune = rune;
        }

        return width;
    }

    private void emitVisualGlyph(
        in ResolvedGlyph resolved,
        float penX,
        float baselineY,
        float fontSize,
        int sourceCharIndex,
        int lineIndex)
    {
        if (resolved.Texture is null || !resolved.Metrics.HasVisualBounds)
            return;

        var metrics = resolved.Metrics;
        var rect = new RectangleF(
            penX + (metrics.Offset.X * fontSize),
            baselineY + (metrics.Offset.Y * fontSize),
            metrics.Size.X * fontSize,
            metrics.Size.Y * fontSize);

        if (glyphCount == glyphBuffer.Length)
        {
            var nextCapacity = glyphBuffer.Length == 0 ? 32 : glyphBuffer.Length * 2;
            Array.Resize(ref glyphBuffer, nextCapacity);
        }

        glyphBuffer[glyphCount++] = new TextBuilderGlyph(
            rect,
            metrics.TextureCoords,
            resolved.Texture,
            resolved.Kind,
            resolved.MsdfParameters,
            sourceCharIndex,
            lineIndex);
    }

    private void addLine(int startGlyphIndex, int count, float width)
    {
        if (LineCount == lineBuffer.Length)
        {
            var nextCapacity = lineBuffer.Length == 0 ? 8 : lineBuffer.Length * 2;
            Array.Resize(ref lineBuffer, nextCapacity);
        }

        lineBuffer[LineCount++] = new LineRecord(startGlyphIndex, count, width);
    }

    private void appendSingleLineHistory(int glyphEndIndex, int caretSlotEndIndex, float penX, float lineWidth, Rune rune)
    {
        if (singleLineHistoryCount == singleLineHistory.Length)
        {
            var nextCapacity = singleLineHistory.Length == 0 ? 32 : singleLineHistory.Length * 2;
            Array.Resize(ref singleLineHistory, nextCapacity);
        }

        singleLineHistory[singleLineHistoryCount++] = new PlacedRuneRecord(glyphEndIndex, caretSlotEndIndex, penX, lineWidth, rune);
    }

    private void appendCaretSlot(int charStart, int charEnd, float startX, float endX, int lineIndex)
    {
        if (caretSlotCount == caretSlotBuffer.Length)
        {
            var nextCapacity = caretSlotBuffer.Length == 0 ? 32 : caretSlotBuffer.Length * 2;
            Array.Resize(ref caretSlotBuffer, nextCapacity);
        }

        caretSlotBuffer[caretSlotCount++] = new CaretSlot(charStart, charEnd, startX, endX, lineIndex);
    }

    private static float computeFixedAdvance(IFontStore store, FontUsage font, float fontSize)
    {
        if (store.TryGetGlyph(font, new Rune('0'), out var zeroGlyph) && zeroGlyph.Metrics.XAdvance > 0f)
            return zeroGlyph.Metrics.XAdvance * fontSize;

        if (store.TryGetGlyph(font, new Rune('M'), out var mGlyph) && mGlyph.Metrics.XAdvance > 0f)
            return mGlyph.Metrics.XAdvance * fontSize;

        return fallback_fixed_width_em * fontSize;
    }

    private static Rune decodeNextRune(ReadOnlySpan<char> text, ref int index)
    {
        var status = Rune.DecodeFromUtf16(text[index..], out var rune, out var charsConsumed);
        index += charsConsumed > 0 ? charsConsumed : 1;
        return status == OperationStatus.Done ? rune : Rune.ReplacementChar;
    }

    private readonly struct LineRecord
    {
        public LineRecord(int startGlyphIndex, int glyphCount, float width)
        {
            StartGlyphIndex = startGlyphIndex;
            GlyphCount = glyphCount;
            Width = width;
        }

        public int StartGlyphIndex { get; }

        public int GlyphCount { get; }

        public float Width { get; }
    }

    private readonly struct PlacedRuneRecord
    {
        public PlacedRuneRecord(int glyphEndIndex, int caretSlotEndIndex, float penX, float lineWidth, Rune rune)
        {
            GlyphEndIndex = glyphEndIndex;
            CaretSlotEndIndex = caretSlotEndIndex;
            PenX = penX;
            LineWidth = lineWidth;
            Rune = rune;
        }

        public int GlyphEndIndex { get; }

        public int CaretSlotEndIndex { get; }

        public float PenX { get; }

        public float LineWidth { get; }

        public Rune Rune { get; }
    }

    private readonly struct CaretSlot
    {
        public CaretSlot(int charStart, int charEnd, float startX, float endX, int lineIndex)
        {
            CharStart = charStart;
            CharEnd = charEnd;
            StartX = startX;
            EndX = endX;
            LineIndex = lineIndex;
        }

        public int CharStart { get; }

        public int CharEnd { get; }

        public float StartX { get; }

        public float EndX { get; }

        public int LineIndex { get; }

        public CaretSlot WithOffset(float deltaX, int lineIndex)
            => new(CharStart, CharEnd, StartX + deltaX, EndX + deltaX, lineIndex);
    }
}
