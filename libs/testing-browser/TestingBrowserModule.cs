namespace kajarlabs.Framework.Testing.Browser;

internal static class TestingBrowserModule
{
    internal const string PACKAGE_ID = "kajarlabs.Framework.Testing.Browser";

    internal static Type TestingSeamType => typeof(TestScene);

    internal static Type UISeamType => typeof(UI.Button);
}
