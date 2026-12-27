---
title: Screens & UI Controls
description: Build navigable menus and interactive layouts with kajarlabs.Framework.UI (ScreenStack, FillFlowContainer, Button, ScrollContainer, and TextBox).
---

# Screens & UI Controls

The `kajarlabs.Framework.UI` package provides higher-level navigation, layout, and interactive controls built on top of `kajarlabs.Framework`'s scene graph and input system.

## Screen Navigation (`Screen` & `ScreenStack`)

Structure application states (main menu, settings, gameplay, pause) as `Screen` subclasses managed by a `ScreenStack`:

- `Push(Screen)` loads and activates a child screen, calling `OnSuspending` on the previous screen and `OnEntering` on the new one.
- `Exit()` pops the current screen, calling `OnExiting` on the popped screen and `OnResuming` on the underlying screen.
- Screens support scoped dependency injection (`[Cached]` / `[Resolved]`) and async loading cleanly under NativeAOT.

## Layout & Interactive Controls

- **`FillFlowContainer`**: Arranges children horizontally (`FillDirection.Horizontal`), vertically (`FillDirection.Vertical`), or wrapping (`FillDirection.Full`) with configurable `Spacing`.
- **`ClickableContainer` & `Button`**: Handles hover, press, click, disabled state, and keyboard activation cleanly.
- **`ScrollContainer` & `Scrollbar`**: Smooth wheel and drag scrolling with clipped viewport masking and draggable scrollbar thumb.
- **`TextBox`**: Full Unicode text editing with caret navigation, selection, clipboard copy/cut/paste (`IClipboard`), and OS IME composition (`OnTextEditing` / `SetTextInputArea`).

See [`samples/ui-menu`](../../samples/ui-menu) for a complete interactive menu showcasing all `kajarlabs.Framework.UI` controls together.
