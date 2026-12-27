---
title: Fonts & Text Rendering
description: Render crisp MSDF and rasterized TrueType text with FontUsage, FontCache, and SpriteText.
---

# Fonts & Text Rendering

`kajarlabs.Framework` includes first-class text rendering supporting both **MSDF (Multi-channel Signed Distance Field)** atlases for resolution-independent scaling and **runtime TrueType rasterization** (`StbTrueTypeNext`) for arbitrary Unicode fonts.

## Built-In Inter Font & `SpriteText`

`Game.Fonts` ships with a bundled MSDF **Inter** font family (`FontUsage.DEFAULT`), so you can render crisp text immediately without bundling external font assets:

```csharp
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

Root.Add(new SpriteText
{
    Text = "Hello kajarlabs.Framework!",
    Font = new FontUsage("Inter", size: 32f, weight: "Bold"),
    Anchor = Anchor.Centre,
    Origin = Anchor.Centre,
    Color = Color4.WHITE,
});
```

## Layout Features on `SpriteText`

- **Single-line & multiline wrapping**: Set `AllowMultiline = true` and `MaxWidth = 360f` to wrap text automatically at word boundaries.
- **Alignment**: `TextAlignment.Left`, `TextAlignment.Centre`, or `TextAlignment.Right`.
- **Truncation**: Set `Truncate = true` with `MaxWidth` (and optional `EllipsisString`) for single-line ellipsis truncation.
- **Zero-allocation steady state**: `TextBuilder` and `FontCache` reuse internal buffers so unchanged frames and warm glyph/kerning lookups allocate zero bytes.

## Loading Custom Fonts

Register custom MSDF atlases or `.ttf` / `.otf` TrueType files under `Fonts/` in `Game.Resources` and register them with `FontCache` (or resolve `FontCache` via `[Resolved]`). See [`samples/text-rendering`](../../samples/text-rendering) for a side-by-side comparison of MSDF zoom clarity, rasterized TrueType glyphs, multiline wrapping, and auto-sized badges.
