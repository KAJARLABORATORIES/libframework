using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.TextureLoading;

TimeSpan? autoExitAfter = null;
var runBenchmark = false;
var benchmarkIterations = 0;

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--benchmark")
    {
        runBenchmark = true;
    }
    else if (args[i] == "--iterations" && i + 1 < args.Length && int.TryParse(args[i + 1], out var iterations) && iterations > 0)
    {
        benchmarkIterations = iterations;
        i++;
    }
    else if (args[i] == "--duration" && i + 1 < args.Length && double.TryParse(args[i + 1], out var seconds) && seconds > 0)
    {
        autoExitAfter = TimeSpan.FromSeconds(seconds);
        i++;
    }
}

if (runBenchmark)
{
    TextureLoadingBenchmarkRunner.Run(benchmarkIterations);
    return;
}

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "TextureLoadingSample",
    WindowTitle = "kajarlabs.Framework - Texture Loading (Embedded, Disk Override, Async & Samplers)",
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
    using var game = new TextureLoadingGame(autoExitAfter);
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
