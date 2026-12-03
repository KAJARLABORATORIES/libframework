using kajarlabs.Framework.IO.Resources;

namespace kajarlabs.Framework.Text;

/// <summary>
/// Metadata and embedded resource provider for the built-in Inter font family (18 pre-baked MSDF faces, SIL OFL 1.1).
/// </summary>
internal static class BuiltInInterFonts
{
    public const string FAMILY_NAME = FontUsage.DEFAULT_FAMILY;
    public const string RESOURCE_PREFIX = "kajarlabs.Framework.Resources.Fonts.Inter";

    public static readonly AssemblyResourceProvider RESOURCES = new(typeof(BuiltInInterFonts).Assembly, RESOURCE_PREFIX);

    public static readonly BuiltInFontFace[] FACES =
    [
        new("Thin", false, "Inter-Thin"),
        new("Thin", true, "Inter-ThinItalic"),
        new("ExtraLight", false, "Inter-ExtraLight"),
        new("ExtraLight", true, "Inter-ExtraLightItalic"),
        new("Light", false, "Inter-Light"),
        new("Light", true, "Inter-LightItalic"),
        new("Regular", false, "Inter-Regular"),
        new("Regular", true, "Inter-Italic"),
        new("Medium", false, "Inter-Medium"),
        new("Medium", true, "Inter-MediumItalic"),
        new("SemiBold", false, "Inter-SemiBold"),
        new("SemiBold", true, "Inter-SemiBoldItalic"),
        new("Bold", false, "Inter-Bold"),
        new("Bold", true, "Inter-BoldItalic"),
        new("ExtraBold", false, "Inter-ExtraBold"),
        new("ExtraBold", true, "Inter-ExtraBoldItalic"),
        new("Black", false, "Inter-Black"),
        new("Black", true, "Inter-BlackItalic"),
    ];

    internal readonly record struct BuiltInFontFace(string Weight, bool Italic, string ResourceBaseName);
}
