using System.Globalization;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.GoDino;

var windowWidth = 1280;
var windowHeight = 720;
TimeSpan? autoExitAfter = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--fhd":
            windowWidth = 1920;
            windowHeight = 1080;
            break;

        case "--width" when i + 1 < args.Length
            && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedW)
            && parsedW > 0:
            windowWidth = parsedW;
            i++;
            break;

        case "--height" when i + 1 < args.Length
            && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedH)
            && parsedH > 0:
            windowHeight = parsedH;
            i++;
            break;

        case "--duration" when i + 1 < args.Length
            && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0:
            autoExitAfter = TimeSpan.FromSeconds(seconds);
            i++;
            break;
    }
}

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "GoDino",
    WindowTitle = "GO DINO! - kajarlabs.Framework",
    WindowWidth = windowWidth,
    WindowHeight = windowHeight,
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
    using var game = new GoDinoGame(autoExitAfter);
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
