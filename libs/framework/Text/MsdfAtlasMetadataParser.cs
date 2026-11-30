using System.Numerics;
using System.Text;
using System.Text.Json;
using kajarlabs.Framework.Graphics;
using kajarlabs.Framework.Numerics;

namespace kajarlabs.Framework.Text;

/// <summary>
/// <see cref="Utf8JsonReader"/> parser for <c>msdf-atlas-gen</c> JSON metadata.
/// </summary>
internal static class MsdfAtlasMetadataParser
{
    public const int MAX_METADATA_BYTES = 16 * 1024 * 1024;

    private const int replacement_character_codepoint = 0xFFFD;

    private static readonly JsonReaderOptions reader_options = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 16,
    };

    public static ulong PackKerningKey(int leftUnicode, int rightUnicode)
        => ((ulong)(uint)leftUnicode << 32) | (uint)rightUnicode;

    public static ParsedMsdfAtlasMetadata Parse(ReadOnlySpan<byte> utf8Json)
    {
        if (utf8Json.IsEmpty)
            throw new InvalidDataException("MSDF atlas metadata JSON is empty.");

        if (utf8Json.Length > MAX_METADATA_BYTES)
        {
            throw new InvalidDataException(
                $"MSDF atlas metadata size {utf8Json.Length} exceeds maximum allowed size of {MAX_METADATA_BYTES} bytes.");
        }

        // Strip optional UTF-8 BOM.
        if (utf8Json.Length >= 3 && utf8Json[0] == 0xEF && utf8Json[1] == 0xBB && utf8Json[2] == 0xBF)
            utf8Json = utf8Json[3..];

        if (utf8Json.IsEmpty)
            throw new InvalidDataException("MSDF atlas metadata JSON is empty.");

        try
        {
            return parseCore(utf8Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Malformed MSDF atlas JSON metadata.", ex);
        }
    }

    private static ParsedMsdfAtlasMetadata parseCore(ReadOnlySpan<byte> utf8Json)
    {
        var reader = new Utf8JsonReader(utf8Json, reader_options);

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new InvalidDataException("MSDF atlas metadata root must be a JSON object.");

        var hasAtlas = false;
        var hasMetrics = false;
        var hasGlyphs = false;
        var hasKerning = false;

        RawAtlasHeader atlas = default;
        RawMetrics metrics = default;
        List<RawGlyph>? rawGlyphs = null;
        List<RawKerning>? rawKerning = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException("Expected property name in MSDF atlas metadata root object.");

            if (reader.ValueTextEquals("atlas"u8))
            {
                if (hasAtlas)
                    throw new InvalidDataException("Duplicate 'atlas' section in MSDF atlas metadata.");

                atlas = readAtlasSection(ref reader);
                hasAtlas = true;
            }
            else if (reader.ValueTextEquals("metrics"u8))
            {
                if (hasMetrics)
                    throw new InvalidDataException("Duplicate 'metrics' section in MSDF atlas metadata.");

                metrics = readMetricsSection(ref reader);
                hasMetrics = true;
            }
            else if (reader.ValueTextEquals("glyphs"u8))
            {
                if (hasGlyphs)
                    throw new InvalidDataException("Duplicate 'glyphs' section in MSDF atlas metadata.");

                rawGlyphs = readGlyphsSection(ref reader);
                hasGlyphs = true;
            }
            else if (reader.ValueTextEquals("kerning"u8))
            {
                if (hasKerning)
                    throw new InvalidDataException("Duplicate 'kerning' section in MSDF atlas metadata.");

                rawKerning = readKerningSection(ref reader);
                hasKerning = true;
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException("Unexpected end of MSDF atlas metadata.");

                reader.Skip();
            }
        }

        if (reader.Read())
            throw new InvalidDataException("Unexpected trailing tokens after MSDF atlas metadata object.");

        if (!hasAtlas)
            throw new InvalidDataException("MSDF atlas metadata is missing the required 'atlas' section.");

        if (!hasMetrics)
            throw new InvalidDataException("MSDF atlas metadata is missing the required 'metrics' section.");

        if (!hasGlyphs || rawGlyphs is null)
            throw new InvalidDataException("MSDF atlas metadata is missing the required 'glyphs' section.");

        return normalizeMetadata(in atlas, in metrics, rawGlyphs, rawKerning);
    }

    private static RawAtlasHeader readAtlasSection(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new InvalidDataException("MSDF metadata 'atlas' section must be a JSON object.");

        var hasType = false;
        var hasDistanceRange = false;
        var hasWidth = false;
        var hasHeight = false;

        var distanceRange = 0f;
        var width = 0;
        var height = 0;
        var yOriginTop = false;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException("Expected property name in 'atlas' section.");

            if (reader.ValueTextEquals("type"u8))
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                    throw new InvalidDataException("MSDF metadata 'atlas.type' must be a string.");

                var atlasType = reader.GetString();

                if (!string.Equals(atlasType, "msdf", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(atlasType, "mtsdf", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        $"Unsupported MSDF atlas type '{atlasType}'. Expected 'msdf' or 'mtsdf'.");
                }

                hasType = true;
            }
            else if (reader.ValueTextEquals("distanceRange"u8))
            {
                distanceRange = readFiniteFloatProperty(ref reader, "atlas.distanceRange");
                hasDistanceRange = true;
            }
            else if (reader.ValueTextEquals("width"u8))
            {
                width = readInt32Property(ref reader, "atlas.width");
                hasWidth = true;
            }
            else if (reader.ValueTextEquals("height"u8))
            {
                height = readInt32Property(ref reader, "atlas.height");
                hasHeight = true;
            }
            else if (reader.ValueTextEquals("yOrigin"u8))
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.String)
                    throw new InvalidDataException("MSDF metadata 'atlas.yOrigin' must be a string.");

                var yOrigin = reader.GetString();

                if (string.Equals(yOrigin, "bottom", StringComparison.OrdinalIgnoreCase))
                    yOriginTop = false;
                else if (string.Equals(yOrigin, "top", StringComparison.OrdinalIgnoreCase))
                    yOriginTop = true;
                else
                    throw new InvalidDataException($"Unsupported MSDF atlas yOrigin '{yOrigin}'. Expected 'bottom' or 'top'.");
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException("Unexpected end of 'atlas' section.");

                reader.Skip();
            }
        }

        if (!hasType)
            throw new InvalidDataException("MSDF metadata 'atlas' section is missing required 'type'.");

        if (!hasDistanceRange || distanceRange <= 0f)
            throw new InvalidDataException("MSDF metadata 'atlas.distanceRange' must be a positive finite number.");

        if (!hasWidth || width <= 0)
            throw new InvalidDataException("MSDF metadata 'atlas.width' must be a positive integer.");

        if (!hasHeight || height <= 0)
            throw new InvalidDataException("MSDF metadata 'atlas.height' must be a positive integer.");

        return new RawAtlasHeader(distanceRange, width, height, yOriginTop);
    }

    private static RawMetrics readMetricsSection(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new InvalidDataException("MSDF metadata 'metrics' section must be a JSON object.");

        var emSize = 1f;
        var hasLineHeight = false;
        var hasAscender = false;
        var hasDescender = false;

        var lineHeight = 0f;
        var ascender = 0f;
        var descender = 0f;
        var underlineY = 0f;
        var underlineThickness = 0f;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException("Expected property name in 'metrics' section.");

            if (reader.ValueTextEquals("emSize"u8))
            {
                emSize = readFiniteFloatProperty(ref reader, "metrics.emSize");
            }
            else if (reader.ValueTextEquals("lineHeight"u8))
            {
                lineHeight = readFiniteFloatProperty(ref reader, "metrics.lineHeight");
                hasLineHeight = true;
            }
            else if (reader.ValueTextEquals("ascender"u8))
            {
                ascender = readFiniteFloatProperty(ref reader, "metrics.ascender");
                hasAscender = true;
            }
            else if (reader.ValueTextEquals("descender"u8))
            {
                descender = readFiniteFloatProperty(ref reader, "metrics.descender");
                hasDescender = true;
            }
            else if (reader.ValueTextEquals("underlineY"u8))
            {
                underlineY = readFiniteFloatProperty(ref reader, "metrics.underlineY");
            }
            else if (reader.ValueTextEquals("underlineThickness"u8))
            {
                underlineThickness = readFiniteFloatProperty(ref reader, "metrics.underlineThickness");
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException("Unexpected end of 'metrics' section.");

                reader.Skip();
            }
        }

        if (emSize <= 0f)
            throw new InvalidDataException("MSDF metadata 'metrics.emSize' must be positive.");

        if (!hasLineHeight)
            throw new InvalidDataException("MSDF metadata 'metrics' section is missing required 'lineHeight'.");

        if (!hasAscender)
            throw new InvalidDataException("MSDF metadata 'metrics' section is missing required 'ascender'.");

        if (!hasDescender)
            throw new InvalidDataException("MSDF metadata 'metrics' section is missing required 'descender'.");

        return new RawMetrics(emSize, lineHeight, ascender, descender, underlineY, underlineThickness);
    }

    private static List<RawGlyph> readGlyphsSection(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
            throw new InvalidDataException("MSDF metadata 'glyphs' section must be a JSON array.");

        var glyphs = new List<RawGlyph>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                return glyphs;

            if (reader.TokenType != JsonTokenType.StartObject)
                throw new InvalidDataException("Each entry in MSDF metadata 'glyphs' must be a JSON object.");

            glyphs.Add(readGlyphObject(ref reader));
        }

        throw new InvalidDataException("Unexpected end of 'glyphs' array.");
    }

    private static RawGlyph readGlyphObject(ref Utf8JsonReader reader)
    {
        var hasUnicode = false;
        var unicode = 0;
        var hasIndex = false;
        var index = 0;
        var hasAdvance = false;
        var advance = 0f;
        var hasPlaneBounds = false;
        RawBounds planeBounds = default;
        var hasAtlasBounds = false;
        RawBounds atlasBounds = default;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException("Expected property name in glyph object.");

            if (reader.ValueTextEquals("unicode"u8))
            {
                unicode = readInt32Property(ref reader, "glyph.unicode");

                if (!Rune.IsValid(unicode))
                {
                    throw new InvalidDataException(
                        $"MSDF glyph contains invalid Unicode scalar value {unicode}.");
                }

                hasUnicode = true;
            }
            else if (reader.ValueTextEquals("index"u8))
            {
                index = readInt32Property(ref reader, "glyph.index");

                if (index < 0)
                    throw new InvalidDataException($"MSDF glyph index {index} cannot be negative.");

                hasIndex = true;
            }
            else if (reader.ValueTextEquals("advance"u8))
            {
                advance = readFiniteFloatProperty(ref reader, "glyph.advance");
                hasAdvance = true;
            }
            else if (reader.ValueTextEquals("planeBounds"u8))
            {
                planeBounds = readBoundsObject(ref reader, "glyph.planeBounds");
                hasPlaneBounds = true;
            }
            else if (reader.ValueTextEquals("atlasBounds"u8))
            {
                atlasBounds = readBoundsObject(ref reader, "glyph.atlasBounds");
                hasAtlasBounds = true;
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException("Unexpected end of glyph object.");

                reader.Skip();
            }
        }

        if (!hasUnicode && !hasIndex)
            throw new InvalidDataException("MSDF glyph entry must specify 'unicode' or 'index'.");

        if (!hasAdvance)
            throw new InvalidDataException("MSDF glyph entry is missing required 'advance'.");

        if (hasPlaneBounds != hasAtlasBounds)
        {
            throw new InvalidDataException(
                "MSDF glyph entry must specify both 'planeBounds' and 'atlasBounds', or neither.");
        }

        return new RawGlyph(hasUnicode, unicode, hasIndex, index, advance, hasPlaneBounds, planeBounds, atlasBounds);
    }

    private static List<RawKerning> readKerningSection(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray)
            throw new InvalidDataException("MSDF metadata 'kerning' section must be a JSON array.");

        var entries = new List<RawKerning>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                return entries;

            if (reader.TokenType != JsonTokenType.StartObject)
                throw new InvalidDataException("Each entry in MSDF metadata 'kerning' must be a JSON object.");

            entries.Add(readKerningObject(ref reader));
        }

        throw new InvalidDataException("Unexpected end of 'kerning' array.");
    }

    private static RawKerning readKerningObject(ref Utf8JsonReader reader)
    {
        var hasUnicode1 = false;
        var hasUnicode2 = false;
        var hasAdvance = false;
        var unicode1 = 0;
        var unicode2 = 0;
        var advance = 0f;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException("Expected property name in kerning object.");

            if (reader.ValueTextEquals("unicode1"u8))
            {
                unicode1 = readInt32Property(ref reader, "kerning.unicode1");

                if (!Rune.IsValid(unicode1))
                    throw new InvalidDataException($"MSDF kerning entry contains invalid unicode1 {unicode1}.");

                hasUnicode1 = true;
            }
            else if (reader.ValueTextEquals("unicode2"u8))
            {
                unicode2 = readInt32Property(ref reader, "kerning.unicode2");

                if (!Rune.IsValid(unicode2))
                    throw new InvalidDataException($"MSDF kerning entry contains invalid unicode2 {unicode2}.");

                hasUnicode2 = true;
            }
            else if (reader.ValueTextEquals("advance"u8))
            {
                advance = readFiniteFloatProperty(ref reader, "kerning.advance");
                hasAdvance = true;
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException("Unexpected end of kerning object.");

                reader.Skip();
            }
        }

        if (!hasUnicode1 || !hasUnicode2 || !hasAdvance)
            throw new InvalidDataException("MSDF kerning entry must specify 'unicode1', 'unicode2', and 'advance'.");

        return new RawKerning(unicode1, unicode2, advance);
    }

    private static RawBounds readBoundsObject(ref Utf8JsonReader reader, string fieldName)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new InvalidDataException($"MSDF metadata '{fieldName}' must be a JSON object.");

        var hasLeft = false;
        var hasBottom = false;
        var hasRight = false;
        var hasTop = false;
        var left = 0f;
        var bottom = 0f;
        var right = 0f;
        var top = 0f;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new InvalidDataException($"Expected property name in '{fieldName}'.");

            if (reader.ValueTextEquals("left"u8))
            {
                left = readFiniteFloatProperty(ref reader, $"{fieldName}.left");
                hasLeft = true;
            }
            else if (reader.ValueTextEquals("bottom"u8))
            {
                bottom = readFiniteFloatProperty(ref reader, $"{fieldName}.bottom");
                hasBottom = true;
            }
            else if (reader.ValueTextEquals("right"u8))
            {
                right = readFiniteFloatProperty(ref reader, $"{fieldName}.right");
                hasRight = true;
            }
            else if (reader.ValueTextEquals("top"u8))
            {
                top = readFiniteFloatProperty(ref reader, $"{fieldName}.top");
                hasTop = true;
            }
            else
            {
                if (!reader.Read())
                    throw new InvalidDataException($"Unexpected end of '{fieldName}'.");

                reader.Skip();
            }
        }

        if (!hasLeft || !hasBottom || !hasRight || !hasTop)
            throw new InvalidDataException($"MSDF metadata '{fieldName}' must specify left, bottom, right, and top.");

        return new RawBounds(left, bottom, right, top);
    }

    private static float readFiniteFloatProperty(ref Utf8JsonReader reader, string fieldName)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetSingle(out var value) || !float.IsFinite(value))
            throw new InvalidDataException($"MSDF metadata '{fieldName}' must be a finite number.");

        return value;
    }

    private static int readInt32Property(ref Utf8JsonReader reader, string fieldName)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value))
            throw new InvalidDataException($"MSDF metadata '{fieldName}' must be a 32-bit integer.");

        return value;
    }

    private static ParsedMsdfAtlasMetadata normalizeMetadata(
        in RawAtlasHeader atlas,
        in RawMetrics rawMetrics,
        List<RawGlyph> rawGlyphs,
        List<RawKerning>? rawKerning)
    {
        var invEm = 1f / rawMetrics.EmSize;

        var ascender = rawMetrics.Ascender * invEm;
        var descender = rawMetrics.Descender * invEm;
        var lineHeight = rawMetrics.LineHeight * invEm;
        var underlinePos = rawMetrics.UnderlineY * invEm;
        var underlineThickness = rawMetrics.UnderlineThickness * invEm;

        if (!float.IsFinite(ascender) || ascender <= 0f
            || !float.IsFinite(descender) || descender > 0f
            || !float.IsFinite(lineHeight) || lineHeight <= 0f
            || !float.IsFinite(underlinePos)
            || !float.IsFinite(underlineThickness) || underlineThickness < 0f)
        {
            throw new InvalidDataException("MSDF metadata 'metrics' values are invalid after em normalization.");
        }

        var fontMetrics = new FontMetrics(ascender, descender, lineHeight, underlinePos, underlineThickness);
        var renderParameters = new MsdfRenderParameters(atlas.DistanceRange, atlas.Width, atlas.Height);

        var invWidth = 1f / atlas.Width;
        var invHeight = 1f / atlas.Height;

        var glyphs = new Dictionary<int, GlyphMetrics>(rawGlyphs.Count);
        var hasExplicitFallback = false;
        GlyphMetrics fallbackGlyph = default;

        for (var i = 0; i < rawGlyphs.Count; i++)
        {
            var raw = rawGlyphs[i];
            var normalizedAdvance = raw.Advance * invEm;

            if (!float.IsFinite(normalizedAdvance))
                throw new InvalidDataException("MSDF glyph advance overflowed during em normalization.");

            GlyphMetrics glyphMetrics;

            if (raw.HasBounds)
            {
                var plane = raw.PlaneBounds;
                var atlasRect = raw.AtlasBounds;

                if (plane.Right < plane.Left)
                    throw new InvalidDataException("MSDF glyph planeBounds right cannot be less than left.");

                if (atlasRect.Left < 0f || atlasRect.Right > atlas.Width || atlasRect.Right < atlasRect.Left)
                    throw new InvalidDataException("MSDF glyph atlasBounds horizontal coordinates are out of range.");

                Vector2 offset;
                Vector2 size;
                RectangleF textureCoords;

                if (atlas.YOriginTop)
                {
                    if (plane.Bottom < plane.Top)
                        throw new InvalidDataException("MSDF glyph planeBounds bottom cannot be less than top when yOrigin is 'top'.");

                    if (atlasRect.Top < 0f || atlasRect.Bottom > atlas.Height || atlasRect.Bottom < atlasRect.Top)
                        throw new InvalidDataException("MSDF glyph atlasBounds vertical coordinates are out of range for yOrigin 'top'.");

                    offset = new Vector2(plane.Left * invEm, plane.Top * invEm);
                    size = new Vector2((plane.Right - plane.Left) * invEm, (plane.Bottom - plane.Top) * invEm);
                    textureCoords = new RectangleF(
                        atlasRect.Left * invWidth,
                        atlasRect.Top * invHeight,
                        (atlasRect.Right - atlasRect.Left) * invWidth,
                        (atlasRect.Bottom - atlasRect.Top) * invHeight);
                }
                else
                {
                    if (plane.Top < plane.Bottom)
                        throw new InvalidDataException("MSDF glyph planeBounds top cannot be less than bottom when yOrigin is 'bottom'.");

                    if (atlasRect.Bottom < 0f || atlasRect.Top > atlas.Height || atlasRect.Top < atlasRect.Bottom)
                        throw new InvalidDataException("MSDF glyph atlasBounds vertical coordinates are out of range for yOrigin 'bottom'.");

                    offset = new Vector2(plane.Left * invEm, -plane.Top * invEm);
                    size = new Vector2((plane.Right - plane.Left) * invEm, (plane.Top - plane.Bottom) * invEm);
                    textureCoords = new RectangleF(
                        atlasRect.Left * invWidth,
                        (atlas.Height - atlasRect.Top) * invHeight,
                        (atlasRect.Right - atlasRect.Left) * invWidth,
                        (atlasRect.Top - atlasRect.Bottom) * invHeight);
                }

                if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y)
                    || !float.IsFinite(size.X) || !float.IsFinite(size.Y))
                {
                    throw new InvalidDataException("MSDF glyph geometry overflowed during em normalization.");
                }

                glyphMetrics = new GlyphMetrics(textureCoords, offset, size, normalizedAdvance, pageIndex: 0);
            }
            else
            {
                glyphMetrics = new GlyphMetrics(RectangleF.EMPTY, Vector2.Zero, Vector2.Zero, normalizedAdvance, pageIndex: 0);
            }

            if (raw.HasUnicode)
            {
                if (!glyphs.TryAdd(raw.Unicode, glyphMetrics))
                    throw new InvalidDataException($"MSDF atlas metadata contains duplicate glyph for Unicode U+{raw.Unicode:X4}.");

                if (raw.Unicode == 0)
                {
                    fallbackGlyph = glyphMetrics;
                    hasExplicitFallback = true;
                }
            }
            else if (raw.HasIndex && raw.Index == 0 && !hasExplicitFallback)
            {
                fallbackGlyph = glyphMetrics;
                hasExplicitFallback = true;
            }
        }

        if (!hasExplicitFallback && glyphs.TryGetValue(replacement_character_codepoint, out var replacementGlyph))
        {
            fallbackGlyph = replacementGlyph;
            hasExplicitFallback = true;
        }

        Dictionary<ulong, float>? kerningPairs = null;

        if (rawKerning is { Count: > 0 })
        {
            for (var i = 0; i < rawKerning.Count; i++)
            {
                var entry = rawKerning[i];
                var normalizedKerning = entry.Advance * invEm;

                if (!float.IsFinite(normalizedKerning))
                    throw new InvalidDataException("MSDF kerning advance overflowed during em normalization.");

                var key = PackKerningKey(entry.Unicode1, entry.Unicode2);

                if (normalizedKerning == 0f)
                {
                    kerningPairs?.Remove(key);
                }
                else
                {
                    kerningPairs ??= new Dictionary<ulong, float>(rawKerning.Count);
                    kerningPairs[key] = normalizedKerning;
                }
            }
        }

        return new ParsedMsdfAtlasMetadata(
            fontMetrics,
            renderParameters,
            glyphs,
            hasExplicitFallback,
            fallbackGlyph,
            kerningPairs);
    }

    private readonly struct RawAtlasHeader
    {
        public RawAtlasHeader(float distanceRange, int width, int height, bool yOriginTop)
        {
            DistanceRange = distanceRange;
            Width = width;
            Height = height;
            YOriginTop = yOriginTop;
        }

        public float DistanceRange { get; }

        public int Width { get; }

        public int Height { get; }

        public bool YOriginTop { get; }
    }

    private readonly struct RawMetrics
    {
        public RawMetrics(
            float emSize,
            float lineHeight,
            float ascender,
            float descender,
            float underlineY,
            float underlineThickness)
        {
            EmSize = emSize;
            LineHeight = lineHeight;
            Ascender = ascender;
            Descender = descender;
            UnderlineY = underlineY;
            UnderlineThickness = underlineThickness;
        }

        public float EmSize { get; }

        public float LineHeight { get; }

        public float Ascender { get; }

        public float Descender { get; }

        public float UnderlineY { get; }

        public float UnderlineThickness { get; }
    }

    private readonly struct RawBounds
    {
        public RawBounds(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        public float Left { get; }

        public float Bottom { get; }

        public float Right { get; }

        public float Top { get; }
    }

    private readonly struct RawGlyph
    {
        public RawGlyph(
            bool hasUnicode,
            int unicode,
            bool hasIndex,
            int index,
            float advance,
            bool hasBounds,
            RawBounds planeBounds,
            RawBounds atlasBounds)
        {
            HasUnicode = hasUnicode;
            Unicode = unicode;
            HasIndex = hasIndex;
            Index = index;
            Advance = advance;
            HasBounds = hasBounds;
            PlaneBounds = planeBounds;
            AtlasBounds = atlasBounds;
        }

        public bool HasUnicode { get; }

        public int Unicode { get; }

        public bool HasIndex { get; }

        public int Index { get; }

        public float Advance { get; }

        public bool HasBounds { get; }

        public RawBounds PlaneBounds { get; }

        public RawBounds AtlasBounds { get; }
    }

    private readonly struct RawKerning
    {
        public RawKerning(int unicode1, int unicode2, float advance)
        {
            Unicode1 = unicode1;
            Unicode2 = unicode2;
            Advance = advance;
        }

        public int Unicode1 { get; }

        public int Unicode2 { get; }

        public float Advance { get; }
    }
}

internal readonly struct ParsedMsdfAtlasMetadata
{
    public ParsedMsdfAtlasMetadata(
        FontMetrics metrics,
        MsdfRenderParameters renderParameters,
        Dictionary<int, GlyphMetrics> glyphs,
        bool hasFallbackGlyph,
        GlyphMetrics fallbackGlyph,
        Dictionary<ulong, float>? kerningPairs)
    {
        Metrics = metrics;
        RenderParameters = renderParameters;
        Glyphs = glyphs;
        HasFallbackGlyph = hasFallbackGlyph;
        FallbackGlyph = fallbackGlyph;
        KerningPairs = kerningPairs;
    }

    public FontMetrics Metrics { get; }

    public MsdfRenderParameters RenderParameters { get; }

    public Dictionary<int, GlyphMetrics> Glyphs { get; }

    public bool HasFallbackGlyph { get; }

    public GlyphMetrics FallbackGlyph { get; }

    public Dictionary<ulong, float>? KerningPairs { get; }
}
