using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.EmptyWindow;

using var host = new GameHost(new HostOptions
{
    Organization = "kajarlabs",
    Application = "EmptyWindowSample",
    WindowTitle = "kajarlabs.Framework - Empty Window",
});

ConsoleCancelEventHandler onCancelKeyPress = (_, args) =>
{
    args.Cancel = true;
    host.Exit();
};

Console.CancelKeyPress += onCancelKeyPress;

try
{
    using var game = new EmptyWindowGame();
    host.Run(game);
}
finally
{
    Console.CancelKeyPress -= onCancelKeyPress;
}
