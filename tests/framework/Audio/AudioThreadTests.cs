using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class AudioThreadTests
{
    [Fact]
    public void DefaultsToAudioNameAnd100HzFrequency()
    {
        using var thread = new AudioThread();

        Assert.Equal("Audio", thread.Name);
        Assert.Equal(AudioThread.DEFAULT_FREQUENCY, thread.TargetFrequency);
        Assert.Equal(100.0, AudioThread.DEFAULT_FREQUENCY);
        Assert.Equal(GameThreadState.Stopped, thread.State);
    }

    [Fact]
    public void RunsFramesAndScheduledCallbacksOnDedicatedThread()
    {
        var callerThreadId = Environment.CurrentManagedThreadId;
        var executedThreadId = -1;
        using var frameRan = new ManualResetEventSlim(false);

        using var thread = new AudioThread(targetFrequency: 0, onNewFrame: _ =>
        {
            executedThreadId = Environment.CurrentManagedThreadId;
            frameRan.Set();
        });

        thread.Start();

        try
        {
            Assert.True(frameRan.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.NotEqual(callerThreadId, executedThreadId);
            Assert.True(thread.FrameCount > 0);
        }
        finally
        {
            thread.Stop();
        }

        Assert.Equal(GameThreadState.Stopped, thread.State);
    }
}
