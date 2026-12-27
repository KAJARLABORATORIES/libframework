using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.SpriteBatchBenchmark;

var spriteCount = 10_000;
TimeSpan? autoExitAfter = null;

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--count" && i + 1 < args.Length && int.TryParse(args[i + 1], out var parsedCount) && parsedCount > 0)
    {
        spriteCount = parsedCount;
        i++;
    }
    else if (args[i] == "--duration" && i + 1 < args.Length && double.TryParse(args[i + 1], out var parsedSeconds) && parsedSeconds > 0)
    {
        autoExitAfter = TimeSpan.FromSeconds(parsedSeconds);
        i++;
    }
}

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "SpriteBatchBenchmarkSample",
    WindowTitle = $"kajarlabs.Framework - Sprite Batch Benchmark ({spriteCount:N0} sprites)",
});

ConsoleCancelEventHandler onCancelKeyPress = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    host.Exit();
};

Console.CancelKeyPress += onCancelKeyPress;

try
{
    using var game = new SpriteBatchBenchmarkGame(spriteCount, autoExitAfter);
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
