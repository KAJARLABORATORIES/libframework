using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.DevTools.UI.Controls;

/// <summary>
/// Shared dark DevTools palette, typography, and control factories matching the Next.js/Nuxt DevTools style.
/// </summary>
internal static class DevToolsTheme
{
    public const float COMPACT_DRAWER_HEIGHT = 330f;
    public const float TALL_DRAWER_HEIGHT = 460f;
    public const float HEADER_HEIGHT = 38f;
    public const float NAV_RAIL_WIDTH = 124f;
    public const float PILL_HEIGHT = 32f;
    public const float PILL_MARGIN = 14f;

    public static readonly Color4 SURFACE_DARK = Color4.FromRgba(0x0D1117F2);
    public static readonly Color4 SURFACE_PANEL = Color4.FromRgba(0x161B22F2);
    public static readonly Color4 SURFACE_CARD = Color4.FromRgba(0x0D1117CC);
    public static readonly Color4 BORDER_SUBTLE = Color4.FromRgba(0x30363DFF);

    public static readonly Color4 BUTTON_IDLE = Color4.FromRgba(0x21262DFF);
    public static readonly Color4 BUTTON_HOVER = Color4.FromRgba(0x30363DFF);
    public static readonly Color4 BUTTON_PRESSED = Color4.FromRgba(0x161B22FF);

    public static readonly Color4 ACCENT_BLUE = Color4.FromRgba(0x1F6FEBFF);
    public static readonly Color4 ACCENT_BLUE_BRIGHT = Color4.FromRgba(0x388BFDFF);
    public static readonly Color4 ACCENT_BLUE_TINT = Color4.FromRgba(0x1F6FEB38);

    public static readonly Color4 STATUS_GREEN = Color4.FromRgba(0x3FB950FF);
    public static readonly Color4 STATUS_GREEN_TINT = Color4.FromRgba(0x23863638);
    public static readonly Color4 STATUS_YELLOW = Color4.FromRgba(0xD29922FF);
    public static readonly Color4 STATUS_YELLOW_TINT = Color4.FromRgba(0xD2992230);
    public static readonly Color4 STATUS_RED = Color4.FromRgba(0xF85149FF);
    public static readonly Color4 STATUS_RED_TINT = Color4.FromRgba(0xF8514935);

    public static readonly Color4 TEXT_PRIMARY = Color4.FromRgba(0xE6EDF3FF);
    public static readonly Color4 TEXT_MUTED = Color4.FromRgba(0x8B949EFF);

    public static readonly FontUsage FONT_TITLE = new(size: 13f, weight: "SemiBold");
    public static readonly FontUsage FONT_BODY = new(size: 12f);
    public static readonly FontUsage FONT_SMALL = new(size: 11f);
    public static readonly FontUsage FONT_MONO_STRONG = new(size: 13f, weight: "SemiBold");

    public static Button CreateHeaderButton(string text, float width, Action onClick)
        => new()
        {
            Size = new Vector2(width, 24f),
            Text = text,
            Font = FONT_SMALL,
            BackgroundColor = BUTTON_IDLE,
            HoverColor = BUTTON_HOVER,
            PressedColor = BUTTON_PRESSED,
            TextColor = TEXT_PRIMARY,
            Action = onClick,
        };

    public static string FormatPositionShort(DevToolsPillPosition position)
        => position switch
        {
            DevToolsPillPosition.BottomCenter => "Pill: Bot-C",
            DevToolsPillPosition.BottomLeft => "Pill: Bot-L",
            DevToolsPillPosition.BottomRight => "Pill: Bot-R",
            DevToolsPillPosition.TopLeft => "Pill: Top-L",
            DevToolsPillPosition.TopCenter => "Pill: Top-C",
            DevToolsPillPosition.TopRight => "Pill: Top-R",
            _ => "Pill: Bot-C",
        };
}
