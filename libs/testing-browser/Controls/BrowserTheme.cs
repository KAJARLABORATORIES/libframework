using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Shared palette, layout constants, and button factory for the test browser UI.
/// </summary>
internal static class BrowserTheme
{
    public const float TOOLBAR_HEIGHT = 48f;
    public const float SIDEBAR_WIDTH = 260f;
    public const float STEP_PANEL_WIDTH = 320f;

    public static readonly Color4 SHELL_BG = Color4.FromRgba(0x0D1117FF);
    public static readonly Color4 PANEL_BG = Color4.FromRgba(0x161B22FF);
    public static readonly Color4 BORDER_COLOR = Color4.FromRgba(0x30363DFF);
    public static readonly Color4 VIEWPORT_DARK_BG = Color4.FromRgba(0x0B0E14FF);
    public static readonly Color4 VIEWPORT_CONTRAST_BG = Color4.FromRgba(0x28303DFF);

    public static readonly Color4 BUTTON_IDLE_BG = Color4.FromRgba(0x21262DFF);
    public static readonly Color4 BUTTON_HOVER_BG = Color4.FromRgba(0x30363DFF);
    public static readonly Color4 BUTTON_PRESSED_BG = Color4.FromRgba(0x161B22FF);

    public static readonly Color4 ACCENT_BLUE = Color4.FromRgba(0x1F6FEBFF);
    public static readonly Color4 ACCENT_BLUE_HOVER = Color4.FromRgba(0x388BFDFF);
    public static readonly Color4 ACCENT_BLUE_PRESSED = Color4.FromRgba(0x1158C7FF);

    public static readonly Color4 ACCENT_GREEN = Color4.FromRgba(0x238636FF);
    public static readonly Color4 ACCENT_GREEN_HOVER = Color4.FromRgba(0x2EA043FF);
    public static readonly Color4 ACCENT_GREEN_PRESSED = Color4.FromRgba(0x196C2EFF);

    public static readonly Color4 TEXT_PRIMARY = Color4.FromRgba(0xE6EDF3FF);
    public static readonly Color4 TEXT_MUTED = Color4.FromRgba(0x8B949EFF);

    public static Button CreateToolbarButton(string text, float width, Action onClick)
        => new()
        {
            Size = new Vector2(width, 30f),
            Text = text,
            Font = new FontUsage(size: 12f, weight: "SemiBold"),
            BackgroundColor = BUTTON_IDLE_BG,
            HoverColor = BUTTON_HOVER_BG,
            PressedColor = BUTTON_PRESSED_BG,
            Action = onClick,
        };
}
