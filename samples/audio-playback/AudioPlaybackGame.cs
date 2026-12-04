using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;
using Microsoft.Extensions.Logging;

namespace kajarlabs.Framework.Samples.AudioPlayback;

internal sealed partial class AudioPlaybackGame : Game
{
    private const double beat_interval_ms = 500.0; // 120 BPM
    private const int beats_per_bar = 4;

    private readonly TimeSpan? autoExitAfter;
    private readonly ProceduralSynthSource synthSource = new();
    private readonly BeatPad[] beatPads = new BeatPad[beats_per_bar];
    private readonly BusRow[] busRows = new BusRow[4];
    private readonly SfxPad[] sfxPads = new SfxPad[3];
    private readonly Sample?[] sfxSamples = new Sample?[3];

    private Track? musicTrack;
    private Track? synthTrack;
    private AudioBus? synthBus;
    private AudioClock? audioClock;

    private SpriteText? statusBadgeLabel;
    private Box? statusBadgeBg;
    private ProgressScrubBar? progressBar;
    private SpriteText? beatReadoutLabel;
    private SpriteText? telemetryLeftLabel;
    private SpriteText? telemetryRightLabel;
    private SpriteText? synthStatusLabel;
    private Box? synthAccentBar;

    private int selectedBusIndex;
    private double elapsedRunMs;
    private bool exitRequested;

    public AudioPlaybackGame(TimeSpan? autoExitAfter)
    {
        this.autoExitAfter = autoExitAfter;

        var embeddedAssets = new AssemblyResourceProvider(
            typeof(AudioPlaybackGame).Assembly,
            "kajarlabs.Framework.Samples.AudioPlayback.Assets");
        Resources.AddProvider(embeddedAssets, leaveOpen: false);
    }

    protected override void Load()
    {
        musicTrack = Tracks.Get("groove_120bpm")
            ?? throw new InvalidOperationException("Failed to load embedded groove_120bpm track.");
        musicTrack.Looping = true;

        audioClock = new AudioClock(musicTrack);

        synthBus = Audio.Mixer.CreateBus("Synth", Audio.Mixer.Tracks);
        synthBus.Volume.Value = 0.65;
        synthTrack = Audio.CreateTrack(synthSource, "procedural-synth", synthBus, leaveOpen: true);
        synthTrack.Looping = true;

        sfxSamples[0] = Samples.Get("kick");
        sfxSamples[1] = Samples.Get("snare");
        sfxSamples[2] = Samples.Get("chime");

        var backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.06f, 0.08f, 0.12f, 1f),
            Depth = 30f,
        };

        var bindings = new AudioShowcaseKeyBindingContainer(this)
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        var rootContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Padding = MarginPadding.All(20f),
        };

        var titleLabel = new SpriteText
        {
            Position = Vector2.Zero,
            Text = "Audio Playback & Clock Sync Showcase",
            Font = FontUsage.DEFAULT.With(size: 24f, weight: "Bold"),
            Color = Color4.WHITE,
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        var controlsLabel = new SpriteText
        {
            Position = new Vector2(0f, 32f),
            Text = "Space: Play/Pause | R: Restart | Left/Right: Seek | L: Loop | [/]: Rate | -/=: Offset | Tab/Up/Down/,/.: Mixer | 1/2/3: SFX | G/W: Synth | Esc: Exit",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.66f, 0.74f, 0.86f, 1f),
        };

        var statusBadge = createStatusBadge();
        var beatCard = createBeatSyncCard();
        var telemetryCard = createTelemetryCard();
        var mixerCard = createMixerCard();
        var sfxCard = createSfxCard();
        var synthCard = createSynthCard();

        rootContainer.AddRange([titleLabel, controlsLabel, statusBadge, beatCard, telemetryCard, mixerCard, sfxCard, synthCard]);
        bindings.Add(rootContainer);
        Root.AddRange([backdrop, bindings]);

        audioClock.Start();
        refreshBusRows();
        refreshSynthUi();
        updateLiveReadouts();

        logShowcaseReady(Logger, Audio.DeviceSampleRate, Audio.DeviceChannels, Audio.IsUsingNullBackend);
    }

    protected override void Update()
    {
        base.Update();

        if (audioClock is not null)
        {
            audioClock.ProcessFrame();
            updateBeatVisuals();
            updateLiveReadouts();
        }

        if (autoExitAfter is not { } limit || exitRequested)
            return;

        elapsedRunMs += Root.ElapsedFrameTime;

        if (elapsedRunMs >= limit.TotalMilliseconds)
        {
            exitRequested = true;
            Exit();
        }
    }

    public void TogglePlayPause()
    {
        if (audioClock is null)
            return;

        if (audioClock.IsRunning)
            audioClock.Stop();
        else
            audioClock.Start();

        updateLiveReadouts();
    }

    public void RestartTrack()
    {
        if (audioClock is null)
            return;

        audioClock.Reset();
        audioClock.Start();
        updateLiveReadouts();
    }

    public void SeekRelative(double deltaMs)
    {
        if (audioClock is null || musicTrack is null)
            return;

        var length = Math.Max(0.0, musicTrack.Length);
        var target = Math.Clamp(audioClock.CurrentTime + deltaMs, 0.0, length);
        audioClock.Seek(target);
        updateLiveReadouts();
    }

    public void SeekAbsoluteFraction(double fraction)
    {
        if (audioClock is null || musicTrack is null || musicTrack.Length <= 0.0)
            return;

        var target = Math.Clamp(fraction, 0.0, 1.0) * musicTrack.Length;
        audioClock.Seek(target);
        updateLiveReadouts();
    }

    public void ToggleLooping()
    {
        if (musicTrack is null)
            return;

        musicTrack.Looping = !musicTrack.Looping;
        updateLiveReadouts();
    }

    public void AdjustRate(double delta)
    {
        if (audioClock is null)
            return;

        var next = Math.Round(Math.Clamp(audioClock.Rate + delta, 0.5, 1.5), 2);
        audioClock.Rate = next;
        updateLiveReadouts();
    }

    public void AdjustOffset(double deltaMs)
    {
        if (audioClock is null)
            return;

        audioClock.Offset = Math.Clamp(audioClock.Offset + deltaMs, -50.0, 50.0);
        updateLiveReadouts();
    }

    public void CycleSelectedBus()
    {
        selectedBusIndex = (selectedBusIndex + 1) % busRows.Length;
        refreshBusRows();
    }

    public void SelectBus(int index)
    {
        if (index < 0 || index >= busRows.Length)
            return;

        selectedBusIndex = index;
        refreshBusRows();
    }

    public void AdjustSelectedBusVolume(double delta)
    {
        var bus = getSelectedBus();
        if (bus is null)
            return;

        bus.Volume.Value = Math.Round(Math.Clamp(bus.Volume.Value + delta, 0.0, 1.0), 2);
        refreshBusRows();
    }

    public void AdjustSelectedBusBalance(double delta)
    {
        var bus = getSelectedBus();
        if (bus is null)
            return;

        bus.Balance.Value = Math.Round(Math.Clamp(bus.Balance.Value + delta, -1.0, 1.0), 2);
        refreshBusRows();
    }

    public void TriggerSfx(int index)
    {
        if (index < 0 || index >= sfxSamples.Length)
            return;

        var sample = sfxSamples[index];
        if (sample is null)
            return;

        _ = sample.Play();
        sfxPads[index]?.Flash();
    }

    public void ToggleSynth()
    {
        if (synthTrack is null)
            return;

        if (synthTrack.IsRunning)
            synthTrack.Stop();
        else
            synthTrack.Start();

        refreshSynthUi();
    }

    public void CycleSynthWaveform()
    {
        synthSource.Waveform = synthSource.Waveform switch
        {
            SynthWaveform.Sine => SynthWaveform.Triangle,
            SynthWaveform.Triangle => SynthWaveform.Square,
            _ => SynthWaveform.Sine,
        };

        refreshSynthUi();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            synthTrack?.Dispose();
            synthTrack = null;
            synthSource.Dispose();
            synthBus?.Dispose();
            synthBus = null;
            musicTrack?.Dispose();
            musicTrack = null;
        }

        base.Dispose(disposing);
    }

    private AudioBus? getSelectedBus() => selectedBusIndex switch
    {
        0 => Audio.Mixer.Master,
        1 => Audio.Mixer.Tracks,
        2 => Audio.Mixer.Samples,
        3 => synthBus,
        _ => null,
    };

    private Container createStatusBadge()
    {
        var badge = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(0f, 4f),
            Size = new Vector2(210f, 30f),
        };

        statusBadgeBg = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.14f, 0.24f, 0.34f, 1f),
            Depth = 10f,
        };

        statusBadgeLabel = new SpriteText
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Text = "INITIALIZING",
            Font = FontUsage.DEFAULT.With(size: 13f, weight: "SemiBold"),
            Color = new Color4(0.55f, 0.90f, 1f, 1f),
        };

        badge.AddRange([statusBadgeBg, statusBadgeLabel]);
        return badge;
    }

    private Container createBeatSyncCard()
    {
        var card = createPanel(new Vector2(0f, 62f), new Vector2(620f, 354f));

        var heading = new SpriteText
        {
            Position = new Vector2(18f, 14f),
            Text = "AudioClock Beat Synchronization (120 BPM · 4/4)",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        beatReadoutLabel = new SpriteText
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(-18f, 16f),
            Text = "BAR 1 · BEAT 1",
            Font = FontUsage.DEFAULT.With(size: 14f, weight: "SemiBold", fixedWidth: true),
            Color = new Color4(0.45f, 0.88f, 1f, 1f),
        };

        var subtitle = new SpriteText
        {
            Position = new Vector2(18f, 38f),
            Text = "Pads and playhead animate directly from AudioClock.CurrentTime — click the bar to seek",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.64f, 0.72f, 0.84f, 1f),
        };

        Color4[] padAccents =
        [
            new(0.24f, 0.82f, 0.96f, 1f),
            new(0.36f, 0.86f, 0.62f, 1f),
            new(0.98f, 0.74f, 0.28f, 1f),
            new(0.95f, 0.44f, 0.56f, 1f),
        ];

        for (var i = 0; i < beats_per_bar; i++)
        {
            var pad = new BeatPad(i + 1, padAccents[i])
            {
                Position = new Vector2(18f + (i * 149f), 74f),
                Size = new Vector2(137f, 170f),
            };
            beatPads[i] = pad;
            card.Add(pad);
        }

        progressBar = new ProgressScrubBar(SeekAbsoluteFraction)
        {
            Position = new Vector2(18f, 268f),
            Size = new Vector2(584f, 64f),
        };

        card.AddRange([heading, beatReadoutLabel, subtitle, progressBar]);
        return card;
    }

    private Container createTelemetryCard()
    {
        var card = createPanel(new Vector2(0f, 432f), new Vector2(620f, 288f));

        var heading = new SpriteText
        {
            Position = new Vector2(18f, 14f),
            Text = "Clock & Device Telemetry",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        telemetryLeftLabel = new SpriteText
        {
            Position = new Vector2(18f, 52f),
            Text = string.Empty,
            Font = FontUsage.DEFAULT.With(size: 15f, fixedWidth: true),
            Color = new Color4(0.84f, 0.90f, 0.98f, 1f),
            AllowMultiline = true,
        };

        telemetryRightLabel = new SpriteText
        {
            Position = new Vector2(318f, 52f),
            Text = string.Empty,
            Font = FontUsage.DEFAULT.With(size: 15f, fixedWidth: true),
            Color = new Color4(0.76f, 0.86f, 0.96f, 1f),
            AllowMultiline = true,
        };

        card.AddRange([heading, telemetryLeftLabel, telemetryRightLabel]);
        return card;
    }

    private Container createMixerCard()
    {
        var card = createPanel(new Vector2(636f, 62f), new Vector2(604f, 272f));

        var heading = new SpriteText
        {
            Position = new Vector2(18f, 14f),
            Text = "AudioMixer Bus Hierarchy",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        var hint = new SpriteText
        {
            Position = new Vector2(18f, 36f),
            Text = "Click a row or press Tab to select  ·  Up/Down: Volume  ·  ,/.: Balance",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.64f, 0.72f, 0.84f, 1f),
        };

        string[] labels = ["Master", "  Tracks", "  Samples", "    Synth (IPcmAudioSource)"];
        for (var i = 0; i < busRows.Length; i++)
        {
            var rowIndex = i;
            var row = new BusRow(labels[i], () => SelectBus(rowIndex))
            {
                Position = new Vector2(16f, 66f + (i * 48f)),
                Size = new Vector2(572f, 42f),
            };
            busRows[i] = row;
            card.Add(row);
        }

        card.AddRange([heading, hint]);
        return card;
    }

    private Container createSfxCard()
    {
        var card = createPanel(new Vector2(636f, 350f), new Vector2(604f, 184f));

        var heading = new SpriteText
        {
            Position = new Vector2(18f, 14f),
            Text = "Polyphonic SFX Triggers (SampleStore)",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        var hint = new SpriteText
        {
            Position = new Vector2(18f, 36f),
            Text = "Press 1 / 2 / 3 or click pads repeatedly to layer overlapping channels",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.64f, 0.72f, 0.84f, 1f),
        };

        (string Title, string Hotkey, Color4 Accent)[] padDefs =
        [
            ("Kick", "[1]", new Color4(0.95f, 0.45f, 0.36f, 1f)),
            ("Snare", "[2]", new Color4(0.96f, 0.75f, 0.28f, 1f)),
            ("Chime", "[3]", new Color4(0.34f, 0.86f, 0.74f, 1f)),
        ];

        for (var i = 0; i < padDefs.Length; i++)
        {
            var sfxIndex = i;
            var pad = new SfxPad(padDefs[i].Title, padDefs[i].Hotkey, padDefs[i].Accent, () => TriggerSfx(sfxIndex))
            {
                Position = new Vector2(18f + (i * 194f), 66f),
                Size = new Vector2(180f, 100f),
            };
            sfxPads[i] = pad;
            card.Add(pad);
        }

        card.AddRange([heading, hint]);
        return card;
    }

    private Container createSynthCard()
    {
        var card = createPanel(new Vector2(636f, 550f), new Vector2(604f, 170f));

        synthAccentBar = new Box
        {
            Position = new Vector2(0f, 0f),
            Size = new Vector2(6f, 170f),
            Color = new Color4(0.32f, 0.40f, 0.52f, 1f),
        };

        var heading = new SpriteText
        {
            Position = new Vector2(20f, 14f),
            Text = "Custom IPcmAudioSource Synth (32 kHz -> Native Resampler)",
            Font = FontUsage.DEFAULT.With(size: 16f, weight: "SemiBold"),
            Color = Color4.WHITE,
        };

        var hint = new SpriteText
        {
            Position = new Vector2(20f, 38f),
            Text = "Real-time pull-based PCM generator routed into Mixer.Tracks -> Synth",
            Font = FontUsage.DEFAULT.With(size: 12f),
            Color = new Color4(0.64f, 0.72f, 0.84f, 1f),
        };

        synthStatusLabel = new SpriteText
        {
            Position = new Vector2(20f, 70f),
            Text = string.Empty,
            Font = FontUsage.DEFAULT.With(size: 15f, weight: "SemiBold"),
            Color = new Color4(0.84f, 0.92f, 1f, 1f),
        };

        var toggleBtn = new ActionButton("G: Toggle Synth", new Color4(0.18f, 0.30f, 0.44f, 1f), ToggleSynth)
        {
            Position = new Vector2(20f, 112f),
            Size = new Vector2(180f, 40f),
        };

        var waveBtn = new ActionButton("W: Cycle Waveform", new Color4(0.22f, 0.28f, 0.40f, 1f), CycleSynthWaveform)
        {
            Position = new Vector2(214f, 112f),
            Size = new Vector2(196f, 40f),
        };

        card.AddRange([synthAccentBar, heading, hint, synthStatusLabel, toggleBtn, waveBtn]);
        return card;
    }

    private void updateBeatVisuals()
    {
        if (audioClock is null || musicTrack is null)
            return;

        var currentMs = Math.Max(0.0, audioClock.CurrentTime);
        var totalBeats = currentMs / beat_interval_ms;
        var beatNumber = (int)Math.Floor(totalBeats);
        var beatInBar = beatNumber % beats_per_bar;
        var beatFrac = totalBeats - beatNumber;
        var barNumber = (beatNumber / beats_per_bar) + 1;

        var pulse = audioClock.IsRunning
            ? (float)Math.Exp(-beatFrac * 5.5)
            : 0.25f;

        for (var i = 0; i < beatPads.Length; i++)
            beatPads[i].SetIntensity(i == beatInBar ? pulse : 0f, i == beatInBar);

        beatReadoutLabel?.Text = string.Create(CultureInfo.InvariantCulture, $"BAR {barNumber} · BEAT {beatInBar + 1}");

        var fraction = musicTrack.Length > 0.0
            ? Math.Clamp(currentMs / musicTrack.Length, 0.0, 1.0)
            : 0.0;

        progressBar?.SetProgress(fraction, currentMs, musicTrack.Length);
    }

    private void updateLiveReadouts()
    {
        if (audioClock is null || musicTrack is null)
            return;

        if (statusBadgeLabel is not null && statusBadgeBg is not null)
        {
            if (Audio.IsUsingNullBackend)
            {
                statusBadgeLabel.Text = audioClock.IsRunning ? "NULL BACKEND · RUNNING" : "NULL BACKEND · PAUSED";
                statusBadgeBg.Color = new Color4(0.36f, 0.26f, 0.14f, 1f);
            }
            else if (audioClock.IsRunning)
            {
                statusBadgeLabel.Text = "MINIAUDIO · PLAYING";
                statusBadgeBg.Color = new Color4(0.12f, 0.32f, 0.26f, 1f);
            }
            else
            {
                statusBadgeLabel.Text = "MINIAUDIO · PAUSED";
                statusBadgeBg.Color = new Color4(0.24f, 0.24f, 0.32f, 1f);
            }
        }

        telemetryLeftLabel?.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Clock Time : {audioClock.CurrentTime,8:F1} ms\n"
                + $"Source Time: {audioClock.SourceTime,8:F1} ms\n"
                + $"Clock Drift: {audioClock.Drift,+8:F2} ms\n"
                + $"Clock Rate : {audioClock.Rate,8:F2} x\n"
                + $"Offset     : {audioClock.Offset,+8:F1} ms\n"
                + $"State      : {(audioClock.IsRunning ? "Running" : "Paused")}");

        telemetryRightLabel?.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Track Length: {musicTrack.Length,7:F1} ms\n"
                + $"Looping     : {(musicTrack.Looping ? "On" : "Off")}\n"
                + $"Sample Rate : {Audio.DeviceSampleRate,7} Hz\n"
                + $"Channels    : {Audio.DeviceChannels,7} ch\n"
                + $"Period      : {Audio.DevicePeriodFrames,7} frames\n"
                + $"Backend     : {(Audio.IsUsingNullBackend ? "NullAudio" : "miniaudio")}");

        for (var i = 0; i < sfxPads.Length; i++)
            sfxPads[i]?.SetActiveChannels(sfxSamples[i]?.ActiveChannelCount ?? 0);
    }

    private void refreshBusRows()
    {
        AudioBus?[] buses = [Audio.Mixer.Master, Audio.Mixer.Tracks, Audio.Mixer.Samples, synthBus];
        for (var i = 0; i < busRows.Length; i++)
        {
            var bus = buses[i];
            if (bus is null)
                continue;

            busRows[i].UpdateValues(bus.Volume.Value, bus.Balance.Value, selected: i == selectedBusIndex);
        }
    }

    private void refreshSynthUi()
    {
        var running = synthTrack?.IsRunning == true;

        synthAccentBar?.Color = running ? new Color4(0.32f, 0.88f, 0.66f, 1f) : new Color4(0.30f, 0.36f, 0.46f, 1f);

        synthStatusLabel?.Text = $"Status: {(running ? "ACTIVE" : "MUTED")}   |   Waveform: {synthSource.Waveform}   |   Rate: 32,000 Hz stereo";
    }

    private static Container createPanel(Vector2 position, Vector2 size)
    {
        var panel = new Container
        {
            Position = position,
            Size = size,
            Masking = true,
        };

        panel.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = new Color4(0.10f, 0.13f, 0.19f, 1f),
            Depth = 20f,
        });

        return panel;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AudioPlayback showcase ready ({SampleRate} Hz, {Channels} ch, nullBackend={UsingNull})")]
    private static partial void logShowcaseReady(ILogger logger, int sampleRate, int channels, bool usingNull);

    private sealed class BeatPad : Container
    {
        private readonly Color4 accentColor;
        private readonly Box glowBox;
        private readonly Box meterFill;
        private readonly SpriteText numberLabel;

        public BeatPad(int beatNumber, Color4 accentColor)
        {
            this.accentColor = accentColor;
            Masking = true;

            var bg = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = new Color4(0.14f, 0.18f, 0.26f, 1f),
                Depth = 15f,
            };

            glowBox = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = accentColor,
                Alpha = 0f,
                Depth = 10f,
            };

            meterFill = new Box
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(1f, 6f),
                Color = accentColor,
                Depth = 5f,
            };

            numberLabel = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = beatNumber.ToString(CultureInfo.InvariantCulture),
                Font = FontUsage.DEFAULT.With(size: 46f, weight: "Bold"),
                Color = new Color4(0.70f, 0.78f, 0.90f, 1f),
            };

            AddRange([bg, glowBox, meterFill, numberLabel]);
        }

        public void SetIntensity(float pulse, bool active)
        {
            glowBox.Alpha = 0.08f + (pulse * 0.55f);
            meterFill.Height = 6f + (pulse * 124f);
            numberLabel.Color = active ? Color4.WHITE : new Color4(0.55f, 0.63f, 0.76f, 1f);
            numberLabel.Scale = new Vector2(1f + (pulse * 0.18f));
            meterFill.Color = active ? accentColor : new Color4(0.24f, 0.30f, 0.40f, 1f);
        }
    }

    private sealed class ProgressScrubBar : Container
    {
        private readonly Action<double> onSeekFraction;
        private readonly Box trackBg;
        private readonly Box trackFill;
        private readonly Box playhead;
        private readonly SpriteText timeLabel;

        public ProgressScrubBar(Action<double> onSeekFraction)
        {
            this.onSeekFraction = onSeekFraction;

            trackBg = new Box
            {
                Position = new Vector2(0f, 24f),
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(1f, 18f),
                Color = new Color4(0.16f, 0.21f, 0.30f, 1f),
                Depth = 15f,
            };

            trackFill = new Box
            {
                Position = new Vector2(0f, 24f),
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(0f, 18f),
                Color = new Color4(0.28f, 0.76f, 0.96f, 1f),
                Depth = 10f,
            };

            playhead = new Box
            {
                Position = new Vector2(0f, 20f),
                Size = new Vector2(4f, 26f),
                Color = Color4.WHITE,
                Depth = 2f,
            };

            timeLabel = new SpriteText
            {
                Position = new Vector2(0f, 2f),
                Text = "0.000 s / 4.000 s",
                Font = FontUsage.DEFAULT.With(size: 13f, weight: "SemiBold", fixedWidth: true),
                Color = new Color4(0.80f, 0.88f, 0.98f, 1f),
            };

            AddRange([trackBg, trackFill, playhead, timeLabel]);

            // Beat subdivision markers (8 beats across 4 seconds).
            for (var i = 1; i < 8; i++)
            {
                Add(new Box
                {
                    RelativePositionAxes = Axes.X,
                    Position = new Vector2(i / 8f, 24f),
                    Size = new Vector2(1f, 18f),
                    Color = i == 4 ? new Color4(1f, 1f, 1f, 0.45f) : new Color4(1f, 1f, 1f, 0.18f),
                    Depth = 5f,
                });
            }
        }

        public override bool HandlePositionalInput => true;

        public void SetProgress(double fraction, double currentMs, double lengthMs)
        {
            var clamped = (float)Math.Clamp(fraction, 0.0, 1.0);
            trackFill.Width = clamped;
            playhead.X = Math.Max(0f, (DrawSize.X * clamped) - 2f);
            timeLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Playhead: {currentMs / 1000.0:F3} s / {lengthMs / 1000.0:F3} s");
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (DrawSize.X > 0f)
                onSeekFraction(Math.Clamp(e.MousePosition.X / DrawSize.X, 0.0, 1.0));

            return true;
        }
    }

    private sealed class BusRow : Container
    {
        private readonly Action onSelect;
        private readonly Box bg;
        private readonly Box volumeFill;
        private readonly Box panMarker;
        private readonly SpriteText valueLabel;

        public BusRow(string name, Action onSelect)
        {
            this.onSelect = onSelect;

            bg = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = new Color4(0.13f, 0.17f, 0.24f, 1f),
                Depth = 15f,
            };

            var nameLabel = new SpriteText
            {
                Position = new Vector2(12f, 12f),
                Text = name,
                Font = FontUsage.DEFAULT.With(size: 14f, weight: "SemiBold"),
                Color = Color4.WHITE,
            };

            var volTrack = new Box
            {
                Position = new Vector2(236f, 16f),
                Size = new Vector2(120f, 10f),
                Color = new Color4(0.20f, 0.25f, 0.34f, 1f),
                Depth = 10f,
            };

            volumeFill = new Box
            {
                Position = new Vector2(236f, 16f),
                Size = new Vector2(120f, 10f),
                Color = new Color4(0.32f, 0.84f, 0.68f, 1f),
                Depth = 8f,
            };

            var panTrack = new Box
            {
                Position = new Vector2(372f, 16f),
                Size = new Vector2(76f, 10f),
                Color = new Color4(0.20f, 0.25f, 0.34f, 1f),
                Depth = 10f,
            };

            panMarker = new Box
            {
                Position = new Vector2(408f, 13f),
                Size = new Vector2(4f, 16f),
                Color = new Color4(0.98f, 0.80f, 0.34f, 1f),
                Depth = 6f,
            };

            valueLabel = new SpriteText
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Position = new Vector2(-12f, 0f),
                Text = "100%  C",
                Font = FontUsage.DEFAULT.With(size: 13f, fixedWidth: true),
                Color = new Color4(0.80f, 0.88f, 0.98f, 1f),
            };

            AddRange([bg, nameLabel, volTrack, volumeFill, panTrack, panMarker, valueLabel]);
        }

        public override bool HandlePositionalInput => true;

        public void UpdateValues(double volume, double balance, bool selected)
        {
            bg.Color = selected
                ? new Color4(0.18f, 0.26f, 0.38f, 1f)
                : new Color4(0.13f, 0.17f, 0.24f, 1f);
            volumeFill.Width = (float)(Math.Clamp(volume, 0.0, 1.0) * 120.0);
            panMarker.X = 372f + (float)(((Math.Clamp(balance, -1.0, 1.0) + 1.0) * 0.5) * 72.0);
            valueLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{(int)Math.Round(volume * 100.0),3}%  {balance:+0.00;-0.00; 0.00}");
        }

        protected override bool OnClick(ClickEvent e)
        {
            onSelect();
            return true;
        }
    }

    private sealed class SfxPad : Container
    {
        private readonly Action onTrigger;
        private readonly Box flashOverlay;
        private readonly SpriteText channelsLabel;

        public SfxPad(string title, string hotkey, Color4 accent, Action onTrigger)
        {
            this.onTrigger = onTrigger;
            Masking = true;

            var bg = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = new Color4(0.14f, 0.18f, 0.26f, 1f),
                Depth = 15f,
            };

            var topBar = new Box
            {
                RelativeSizeAxes = Axes.X,
                Size = new Vector2(1f, 5f),
                Color = accent,
                Depth = 10f,
            };

            flashOverlay = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = accent,
                Alpha = 0f,
                Depth = 8f,
            };

            var titleLabel = new SpriteText
            {
                Position = new Vector2(14f, 18f),
                Text = $"{hotkey} {title}",
                Font = FontUsage.DEFAULT.With(size: 16f, weight: "Bold"),
                Color = Color4.WHITE,
            };

            channelsLabel = new SpriteText
            {
                Position = new Vector2(14f, 54f),
                Text = "Active voices: 0",
                Font = FontUsage.DEFAULT.With(size: 13f, fixedWidth: true),
                Color = new Color4(0.70f, 0.78f, 0.90f, 1f),
            };

            AddRange([bg, topBar, flashOverlay, titleLabel, channelsLabel]);
        }

        public override bool HandlePositionalInput => true;

        public void Flash()
        {
            flashOverlay.ClearTransforms();
            flashOverlay.Alpha = 0.55f;
            flashOverlay.FadeTo(0f, 220.0, Easing.OutQuint);
        }

        public void SetActiveChannels(int count)
        {
            channelsLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Active voices: {count}");
        }

        protected override bool OnClick(ClickEvent e)
        {
            onTrigger();
            return true;
        }
    }

    private sealed class ActionButton : Container
    {
        private readonly Action onClick;
        private readonly Box bg;
        private readonly Color4 baseColor;

        public ActionButton(string text, Color4 color, Action onClick)
        {
            this.onClick = onClick;
            baseColor = color;

            bg = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Size = Vector2.One,
                Color = color,
                Depth = 10f,
            };

            var label = new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = text,
                Font = FontUsage.DEFAULT.With(size: 13f, weight: "SemiBold"),
                Color = Color4.WHITE,
            };

            AddRange([bg, label]);
        }

        public override bool HandlePositionalInput => true;

        protected override bool OnHover(HoverEvent e)
        {
            bg.Color = new Color4(
                MathF.Min(1f, baseColor.R + 0.08f),
                MathF.Min(1f, baseColor.G + 0.08f),
                MathF.Min(1f, baseColor.B + 0.08f),
                1f);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
            => bg.Color = baseColor;

        protected override bool OnClick(ClickEvent e)
        {
            onClick();
            return true;
        }
    }
}
