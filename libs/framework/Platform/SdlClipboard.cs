using System.Runtime.ExceptionServices;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Platform;

internal sealed class SdlClipboard : IClipboard
{
    private readonly GameHost host;
    private readonly IPlatformBackend backend;
    private readonly InputThread inputThread;

    public SdlClipboard(GameHost host, IPlatformBackend backend, InputThread inputThread)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(inputThread);

        this.host = host;
        this.backend = backend;
        this.inputThread = inputThread;
    }

    public string? GetText()
    {
        if (inputThread.IsCurrentThread || !host.IsRunning)
            return backend.GetClipboardText();

        if (host.IsExitRequested || inputThread.State != GameThreadState.Running || host.IsInUpdateInitialize)
            return null;

        var tcs = new TaskCompletionSource<(string? Text, Exception? Error)>(TaskCreationOptions.RunContinuationsAsynchronously);

        inputThread.Scheduler.Add(() =>
        {
            try
            {
                tcs.TrySetResult((backend.GetClipboardText(), null));
            }
            catch (Exception ex)
            {
                tcs.TrySetResult((null, ex));
            }
        });

        while (!tcs.Task.Wait(5))
        {
            if (host.IsExitRequested
                || inputThread.State != GameThreadState.Running
                || host.Threads.Update.State == GameThreadState.Stopping)
            {
                return null;
            }
        }

        var (text, error) = tcs.Task.GetAwaiter().GetResult();

        if (error is not null)
            ExceptionDispatchInfo.Capture(error).Throw();

        return text;
    }

    public void SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (inputThread.IsCurrentThread || !host.IsRunning)
        {
            backend.SetClipboardText(text);
            return;
        }

        if (host.IsExitRequested || inputThread.State != GameThreadState.Running)
            return;

        if (host.IsInUpdateInitialize)
        {
            inputThread.Scheduler.Add(() => backend.SetClipboardText(text));
            return;
        }

        var tcs = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);

        inputThread.Scheduler.Add(() =>
        {
            try
            {
                backend.SetClipboardText(text);
                tcs.TrySetResult(null);
            }
            catch (Exception ex)
            {
                tcs.TrySetResult(ex);
            }
        });

        while (!tcs.Task.Wait(5))
        {
            if (host.IsExitRequested
                || inputThread.State != GameThreadState.Running
                || host.Threads.Update.State == GameThreadState.Stopping)
            {
                return;
            }
        }

        var error = tcs.Task.GetAwaiter().GetResult();

        if (error is not null)
            ExceptionDispatchInfo.Capture(error).Throw();
    }
}
