using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.VisualTests.Scenes.Audio;

/// <summary>
/// Visual test verifying <see cref="AudioManager"/>, hierarchical <see cref="AudioMixer"/> /
/// <see cref="AudioBus"/> routing (<see cref="AdjustableAudioComponent.AggregateVolume"/>,
/// <see cref="AdjustableAudioComponent.AggregateBalance"/>, <see cref="AdjustableAudioComponent.AggregateFrequency"/>),
/// procedural <see cref="IPcmAudioSource"/> playback, <see cref="Track"/> transport
/// (<c>Start</c>/<c>Stop</c>/<c>Seek</c>/<c>Reset</c>/<c>Looping</c>), and <see cref="AudioClock"/> synchronization.
/// </summary>
[TestScene(Name = "AudioMixer & Track", Group = "Audio")]
public sealed partial class AudioMixerAndTrackTestScene : TestScene
{
    [Resolved]
    private AudioManager audio = null!;

    private AudioBus? parentBus;
    private AudioBus? childBus;
    private Track? proceduralTrack;
    private AudioClock? audioClock;

    private SpriteText? backendLabel;
    private SpriteText? transportLabel;
    private SpriteText? aggregateLabel;
    private Box? volumeBarFill;
    private Box? positionBarFill;
    private double savedParentVolume = 0.2;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioMixerAndTrackTestScene"/> class.
    /// </summary>
    public AudioMixerAndTrackTestScene()
    {
        AddStep("Create custom AudioBus hierarchy, procedural PCM Track, and AudioClock", () =>
        {
            Clear();
            disposeAudioResources();

            parentBus = audio.Mixer.CreateBus("VisualTestParent", audio.Mixer.Tracks);
            parentBus.Volume.Value = 0.2;
            parentBus.Balance.Value = 0.25;
            parentBus.Frequency.Value = 1.0;

            childBus = audio.Mixer.CreateBus("VisualTestChild", parentBus);
            childBus.Volume.Value = 0.5;
            childBus.Balance.Value = 0.25;
            childBus.Frequency.Value = 1.5;

            var pcmSource = new ProceduralChordSource(sampleRate: 48000, durationSeconds: 4);
            proceduralTrack = audio.CreateTrack(pcmSource, name: "procedural-chord", bus: childBus);
            proceduralTrack.Volume.Value = 0.5;
            proceduralTrack.Balance.Value = 0.1;
            proceduralTrack.Frequency.Value = 1.0;
            proceduralTrack.Looping = true;
            proceduralTrack.RestartPoint = 250.0;

            audioClock = new AudioClock(proceduralTrack);

            var card = new Container
            {
                Position = new Vector2(20f, 20f),
                Size = new Vector2(560f, 260f),
                Masking = true,
                CornerRadius = 12f,
                BorderThickness = 1.5f,
                BorderColor = Color4.FromRgba(0x30363DFF),
                Children =
                [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Size = Vector2.One,
                        Color = Color4.FromRgba(0x161B22FF),
                        Depth = 10f,
                    },
                ],
            };

            var flow = new FillFlowContainer
            {
                Position = new Vector2(20f, 20f),
                Width = 520f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0f, 12f),
            };

            backendLabel = new SpriteText
            {
                Font = new FontUsage(size: 14f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x8B949EFF),
                Text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Backend: {(audio.IsUsingNullBackend ? "NullAudioBackend (Headless)" : "Hardware Audio")} | {audio.DeviceSampleRate} Hz, {audio.DeviceChannels} ch"),
            };

            transportLabel = new SpriteText
            {
                Font = new FontUsage(size: 16f, weight: "SemiBold"),
                Color = Color4.FromRgba(0x58A6FFFF),
            };

            aggregateLabel = new SpriteText
            {
                Font = new FontUsage(size: 14f),
                Color = Color4.FromRgba(0xE6EDF3FF),
            };

            var volumeMeter = createMeter("Aggregate Volume", Color4.FromRgba(0x3FB950FF), out volumeBarFill);
            var positionMeter = createMeter("Track Position / 4000 ms", Color4.FromRgba(0xA371F7FF), out positionBarFill);

            flow.AddRange([backendLabel, transportLabel, aggregateLabel, volumeMeter, positionMeter]);
            card.Add(flow);
            Add(card);

            refreshVisuals();
        });

        AddSliderStep("Parent bus volume", 0.0, 1.0, 0.2, volume =>
        {
            savedParentVolume = volume;
            parentBus?.Volume.Value = volume;
            refreshVisuals();
        });

        AddSliderStep("Track balance", -1.0, 1.0, 0.1, balance =>
        {
            proceduralTrack?.Balance.Value = balance;
            refreshVisuals();
        });

        AddSliderStep("Track frequency", 0.5, 2.0, 1.0, freq =>
        {
            proceduralTrack?.Frequency.Value = freq;
            refreshVisuals();
        });

        AddToggleStep("Mute parent bus", muted =>
        {
            parentBus?.Volume.Value = muted ? 0.0 : savedParentVolume;
            refreshVisuals();
        }, initialValue: false);

        AddToggleStep("Play procedural track", playing =>
        {
            if (proceduralTrack is null)
                return;

            if (playing)
                proceduralTrack.Start();
            else
                proceduralTrack.Stop();

            audioClock?.ProcessFrame();
            refreshVisuals();
        }, initialValue: false);

        AddStep("Verify hierarchical bus aggregation, mute propagation, transport, and AudioClock sync", () =>
        {
            TestAssert.NotNull(parentBus);
            TestAssert.NotNull(childBus);
            TestAssert.NotNull(proceduralTrack);
            TestAssert.NotNull(audioClock);

            TestAssert.True(audio.IsInitialized);
            TestAssert.True(proceduralTrack.IsLoaded);
            TestAssert.True(Math.Abs(proceduralTrack.Length - 4000.0) < 1.0);
            TestAssert.True(proceduralTrack.Looping);
            TestAssert.True(Math.Abs(proceduralTrack.RestartPoint - 250.0) < 0.01);

            // Aggregate volume = Master * Tracks * parentBus(0.2) * childBus(0.5) * track(0.5).
            var expectedBaseVolume = audio.Mixer.Master.AggregateVolume * audio.Mixer.Tracks.Volume.Value * 0.2 * 0.5 * 0.5;
            TestAssert.True(Math.Abs(proceduralTrack.AggregateVolume - expectedBaseVolume) < 0.001);

            // Aggregate balance = parent(0.25) + child(0.25) + track(0.1) = 0.6 (+ any ancestor balance).
            var expectedBalance = Math.Clamp(audio.Mixer.Tracks.AggregateBalance + 0.25 + 0.25 + 0.1, -1.0, 1.0);
            TestAssert.True(Math.Abs(proceduralTrack.AggregateBalance - expectedBalance) < 0.001);

            // Aggregate frequency = Tracks * parent(1.0) * child(1.5) * track(1.0).
            var expectedFreq = audio.Mixer.Tracks.AggregateFrequency * 1.0 * 1.5 * 1.0;
            TestAssert.True(Math.Abs(proceduralTrack.AggregateFrequency - expectedFreq) < 0.001);

            // Muting parent bus zeroes track AggregateVolume without modifying track local Volume.
            parentBus.Volume.Value = 0.0;
            TestAssert.Equal(0.0, proceduralTrack.AggregateVolume);
            TestAssert.Equal(0.5, proceduralTrack.Volume.Value);
            parentBus.Volume.Value = 0.2;

            // Exercise Start -> Seek -> AudioClock.ProcessFrame -> Stop -> Reset.
            proceduralTrack.Start();
            TestAssert.True(proceduralTrack.IsRunning);

            TestAssert.True(proceduralTrack.Seek(1250.0));
            audioClock.Offset = 25.0;
            audioClock.ProcessFrame();
            TestAssert.True(audioClock.IsRunning);
            TestAssert.True(audioClock.CurrentTime >= 1200.0);

            proceduralTrack.Stop();
            audioClock.ProcessFrame();
            TestAssert.False(proceduralTrack.IsRunning);

            proceduralTrack.Reset();
            audioClock.Offset = 0.0;
            audioClock.ProcessFrame();
            TestAssert.True(proceduralTrack.CurrentTime < 1.0);

            refreshVisuals();
        });

        AddAssert("Track and AudioClock finished in clean stopped state with valid bus hierarchy", () =>
        {
            TestAssert.NotNull(parentBus);
            TestAssert.NotNull(childBus);
            TestAssert.NotNull(proceduralTrack);
            TestAssert.NotNull(audioClock);

            TestAssert.False(parentBus.IsDisposed);
            TestAssert.False(childBus.IsDisposed);
            TestAssert.False(proceduralTrack.IsDisposed);
            TestAssert.False(proceduralTrack.IsRunning);
            TestAssert.True(ReferenceEquals(proceduralTrack.Bus, childBus));
            TestAssert.True(ReferenceEquals(childBus.Parent, parentBus));
        });
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        if (audioClock is not null && proceduralTrack is { IsRunning: true })
        {
            audioClock.ProcessFrame();
            refreshVisuals();
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            disposeAudioResources();

        base.Dispose(disposing);
    }

    private void disposeAudioResources()
    {
        audioClock?.ChangeSource(null);
        audioClock = null;

        proceduralTrack?.Stop();
        proceduralTrack?.Dispose();
        proceduralTrack = null;

        childBus?.Dispose();
        childBus = null;

        parentBus?.Dispose();
        parentBus = null;
    }

    private void refreshVisuals()
    {
        if (proceduralTrack is null || audioClock is null)
            return;

        transportLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Track: {(proceduralTrack.IsRunning ? "Playing" : "Stopped")} | Pos: {proceduralTrack.CurrentTime:0.0} ms / {proceduralTrack.Length:0} ms | Clock: {audioClock.CurrentTime:0.0} ms");

        aggregateLabel?.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Aggregate — Vol: {proceduralTrack.AggregateVolume:0.000} | Bal: {proceduralTrack.AggregateBalance:+0.00;-0.00;0.00} | Freq: {proceduralTrack.AggregateFrequency:0.00}x");

        volumeBarFill?.Width = (float)Math.Clamp(proceduralTrack.AggregateVolume, 0.0, 1.0);

        if (positionBarFill is not null && proceduralTrack.Length > 0.0 && double.IsFinite(proceduralTrack.Length))
            positionBarFill.Width = (float)Math.Clamp(proceduralTrack.CurrentTime / proceduralTrack.Length, 0.0, 1.0);
    }

    private static FillFlowContainer createMeter(string caption, Color4 fillColor, out Box fill)
    {
        var row = new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            Width = 1f,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0f, 4f),
        };

        row.Add(new SpriteText
        {
            Text = caption,
            Font = new FontUsage(size: 12f),
            Color = Color4.FromRgba(0x8B949EFF),
        });

        var bar = new Container
        {
            RelativeSizeAxes = Axes.X,
            Size = new Vector2(1f, 16f),
            Masking = true,
            CornerRadius = 6f,
        };

        bar.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = Color4.FromRgba(0x21262DFF),
        });

        fill = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = new Vector2(0f, 1f),
            Color = fillColor,
        };

        bar.Add(fill);
        row.Add(bar);
        return row;
    }

    private sealed class ProceduralChordSource : IPcmAudioSource
    {
        private long currentFrame;

        public ProceduralChordSource(int sampleRate, int durationSeconds)
        {
            SampleRate = sampleRate;
            LengthInFrames = (long)sampleRate * durationSeconds;
        }

        public int SampleRate { get; }

        public int ChannelCount => 2;

        public bool CanSeek => true;

        public long LengthInFrames { get; }

        public int ReadFrames(Span<float> destination)
        {
            var requestedFrames = destination.Length / ChannelCount;
            var startFrame = Volatile.Read(ref currentFrame);
            var remaining = LengthInFrames - startFrame;

            if (remaining <= 0 || requestedFrames <= 0)
                return 0;

            var framesToWrite = (int)Math.Min(requestedFrames, remaining);
            var invSampleRate = 1.0 / SampleRate;

            for (var i = 0; i < framesToWrite; i++)
            {
                var t = (startFrame + i) * invSampleRate;
                var sample = (float)((Math.Sin(2.0 * Math.PI * 261.63 * t)
                    + (0.6 * Math.Sin(2.0 * Math.PI * 329.63 * t))
                    + (0.5 * Math.Sin(2.0 * Math.PI * 392.00 * t))) * 0.12);

                var dst = i * 2;
                destination[dst] = sample;
                destination[dst + 1] = sample;
            }

            Volatile.Write(ref currentFrame, startFrame + framesToWrite);
            return framesToWrite;
        }

        public bool Seek(long frameIndex)
        {
            if (frameIndex < 0 || frameIndex > LengthInFrames)
                return false;

            Volatile.Write(ref currentFrame, frameIndex);
            return true;
        }

        public void Dispose()
        {
        }
    }
}
