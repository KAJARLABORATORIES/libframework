using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing.Tests;

internal sealed class FakeTimeProvider : TimeProvider
{
    private long timestamp;

    public override long TimestampFrequency => 10_000_000L;

    public override long GetTimestamp() => timestamp;

    public void AdvanceMilliseconds(double milliseconds)
        => timestamp += (long)Math.Round(milliseconds * (TimestampFrequency / 1000.0));
}

internal sealed class ManualSourceClock : IClock
{
    public double CurrentTime { get; set; }

    public double Rate { get; set; } = 1.0;

    public bool IsRunning { get; set; } = true;
}
