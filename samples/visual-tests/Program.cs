using System.Globalization;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.VisualTests;
using kajarlabs.Framework.Testing.Browser;

TimeSpan? autoExitAfter = null;

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--duration"
        && i + 1 < args.Length
        && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
        && seconds > 0)
    {
        autoExitAfter = TimeSpan.FromSeconds(seconds);
        i++;
    }
}

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "VisualTests",
    WindowTitle = "kajarlabs.Framework - Visual Test Browser",
    WindowWidth = 1280,
    WindowHeight = 800,
    Resizable = true,
});

ConsoleCancelEventHandler onCancelKeyPress = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    host.Exit();
};

Console.CancelKeyPress += onCancelKeyPress;

try
{
    using var game = new TestBrowserGame(
        VisualTestScenesRegistry.CreateRegistry(),
        new TestBrowserOptions
        {
            AutoRunOnSelect = false,
            InitialSceneName = "Anchoring & Layout",
            AutoExitAfter = autoExitAfter,
        });
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
