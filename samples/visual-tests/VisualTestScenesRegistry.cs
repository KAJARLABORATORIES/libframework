using kajarlabs.Framework.Testing;

namespace kajarlabs.Framework.Samples.VisualTests;

/// <summary>
/// Compile-time, NativeAOT-safe registry discovering every visual <see cref="TestScene"/> in this assembly.
/// Shared by the interactive <see cref="Browser.TestBrowserGame"/> runner and the xUnit v3 test suite.
/// </summary>
[TestSceneRegistry]
public static partial class VisualTestScenesRegistry
{
}
