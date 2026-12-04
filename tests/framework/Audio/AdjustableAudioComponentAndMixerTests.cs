using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Threading;

namespace kajarlabs.Framework.Tests.Audio;

public sealed class AdjustableAudioComponentAndMixerTests
{
    [Fact]
    public void MixerAggregatesAdjustmentsHierarchicallyWithoutDoubleScalingBackendBuses()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var backend = new NullAudioBackend();
        using var manager = new AudioManager(audioThread, backend);

        // Configure master volume before initialization to verify pre-init settings apply on startup.
        manager.Mixer.Master.Volume.Value = 0.5;
        manager.Mixer.Master.Balance.Value = -0.25;
        manager.Mixer.Master.Frequency.Value = 1.5;

        manager.Initialize(enableHardwareAudio: true);

        Assert.True(manager.Mixer.Master.Handle.IsValid);
        Assert.True(manager.Mixer.Tracks.Handle.IsValid);
        Assert.True(manager.Mixer.Samples.Handle.IsValid);

        // Built-in bus receives Master's aggregated values.
        Assert.Equal(0.5, manager.Mixer.Tracks.AggregateVolume, precision: 6);
        Assert.Equal(-0.25, manager.Mixer.Tracks.AggregateBalance, precision: 6);
        Assert.Equal(1.5, manager.Mixer.Tracks.AggregateFrequency, precision: 6);

        // Custom child bus under Tracks.
        using var musicBus = manager.Mixer.CreateBus("Music", manager.Mixer.Tracks);
        musicBus.Volume.Value = 0.4;
        musicBus.Balance.Value = 0.5;
        musicBus.Frequency.Value = 2.0;

        Assert.Equal(0.2, musicBus.AggregateVolume, precision: 6);
        Assert.Equal(0.25, musicBus.AggregateBalance, precision: 6);
        Assert.Equal(3.0, musicBus.AggregateFrequency, precision: 6);

        // Backend bus handles must receive LOCAL parameters (never double-scaled aggregates).
        Assert.True(backend.TryGetBusParameters(manager.Mixer.Master.Handle, out var masterVol, out var masterPan, out var masterPitch));
        Assert.Equal(0.5f, masterVol, precision: 5);
        Assert.Equal(-0.25f, masterPan, precision: 5);
        Assert.Equal(1.5f, masterPitch, precision: 5);

        Assert.True(backend.TryGetBusParameters(musicBus.Handle, out var busVol, out var busPan, out var busPitch));
        Assert.Equal(0.4f, busVol, precision: 5);
        Assert.Equal(0.5f, busPan, precision: 5);
        Assert.Equal(2.0f, busPitch, precision: 5);

        // Built-in buses ignore external Dispose().
        manager.Mixer.Master.Dispose();
        manager.Mixer.Tracks.Dispose();
        manager.Mixer.Samples.Dispose();
        Assert.False(manager.Mixer.Master.IsDisposed);
        Assert.False(manager.Mixer.Tracks.IsDisposed);
        Assert.False(manager.Mixer.Samples.IsDisposed);

        // Custom bus disposes cleanly and removes its backend handle.
        var customHandle = musicBus.Handle;
        musicBus.Dispose();
        Assert.True(musicBus.IsDisposed);
        Assert.False(backend.TryGetBusParameters(customHandle, out _, out _, out _));
    }

    [Fact]
    public void BalanceClampsAcrossHierarchyAndFrequencyClampsToBounds()
    {
        using var audioThread = new AudioThread(targetFrequency: 0);
        using var manager = new AudioManager(audioThread);
        manager.Initialize(enableHardwareAudio: false);

        manager.Mixer.Master.Balance.Value = 0.8;
        manager.Mixer.Tracks.Balance.Value = 0.7;
        Assert.Equal(1.0, manager.Mixer.Tracks.AggregateBalance, precision: 6);

        manager.Mixer.Master.Frequency.Value = 3.0;
        manager.Mixer.Tracks.Frequency.Value = 2.0;
        Assert.Equal(AdjustableAudioComponent.MAX_FREQUENCY, manager.Mixer.Tracks.AggregateFrequency, precision: 6);

        manager.Mixer.Master.Frequency.Value = 0.1;
        manager.Mixer.Tracks.Frequency.Value = 0.1;
        Assert.Equal(AdjustableAudioComponent.MIN_FREQUENCY, manager.Mixer.Tracks.AggregateFrequency, precision: 6);
    }

    [Fact]
    public void CreatingBusWithForeignParentThrowsArgumentException()
    {
        using var threadA = new AudioThread(targetFrequency: 0);
        using var threadB = new AudioThread(targetFrequency: 0);
        using var managerA = new AudioManager(threadA);
        using var managerB = new AudioManager(threadB);

        Assert.Throws<ArgumentException>(() => managerA.Mixer.CreateBus("Invalid", managerB.Mixer.Master));
    }
}
