using System.Buffers.Binary;
using System.Text;
using kajarlabs.Framework.Audio;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.AotSmoke.Checks;

internal static class AudioChecks
{
    public static void Run()
    {
        using var phase9Host = new HeadlessGameHost();
        using var phase9Game = new Phase9AudioSmokeGame();
        phase9Host.RunFrames(phase9Game, 5);

        if (!phase9Game.Verified)
            throw new InvalidOperationException("Phase 9 audio verification failed under NativeAOT.");

        Console.WriteLine("kajarlabs.Framework Phase 9 audio (AudioManager, AudioMixer, TrackStore, SampleStore, AudioClock, IPcmAudioSource) verified under NativeAOT.");
    }
}

internal sealed class SmokePcmAudioSource : IPcmAudioSource
{
    private long cursor;

    public int SampleRate => 32_000;

    public int ChannelCount => 2;

    public bool CanSeek => true;

    public long LengthInFrames => 16_000;

    public bool IsDisposed { get; private set; }

    public int ReadFrames(Span<float> destination)
    {
        var requested = destination.Length / ChannelCount;
        var toWrite = (int)Math.Min(requested, Math.Max(0, LengthInFrames - cursor));

        for (var i = 0; i < toWrite; i++)
        {
            var sample = MathF.Sin((float)(2.0 * Math.PI * 440.0 * (cursor + i) / SampleRate)) * 0.25f;
            destination[i * 2] = sample;
            destination[(i * 2) + 1] = sample;
        }

        cursor += toWrite;
        return toWrite;
    }

    public bool Seek(long frameIndex)
    {
        if (frameIndex < 0 || frameIndex > LengthInFrames)
            return false;

        cursor = frameIndex;
        return true;
    }

    public void Dispose()
        => IsDisposed = true;
}

internal sealed partial class Phase9AudioChild : Drawable
{
    [Resolved]
    public AudioManager ResolvedAudio { get; private set; } = null!;

    [Resolved]
    public TrackStore ResolvedTracks { get; private set; } = null!;

    [Resolved]
    public SampleStore ResolvedSamples { get; private set; } = null!;
}

internal sealed class Phase9AudioSmokeGame : Game
{
    private readonly Phase9AudioChild audioChild = new();

    public bool Verified { get; private set; }

    public Phase9AudioSmokeGame()
    {
        var wavBytes = createSmokeWavBytes(sampleRate: 22_050, durationMs: 250);
        var memory = new MemoryResourceProvider();
        memory.Add("Tracks/smoke.wav", wavBytes);
        memory.Add("Samples/sfx.wav", wavBytes);
        Resources.AddProvider(memory, leaveOpen: false);
    }

    protected override void Load()
    {
        Root.Add(audioChild);

        if (!Audio.IsInitialized
            || !Audio.IsUsingNullBackend
            || !ReferenceEquals(Audio, audioChild.ResolvedAudio)
            || !ReferenceEquals(Tracks, audioChild.ResolvedTracks)
            || !ReferenceEquals(Samples, audioChild.ResolvedSamples))
        {
            throw new InvalidOperationException("Phase 9 AudioManager/TrackStore/SampleStore DI check failed under NativeAOT.");
        }

        using var customBus = Audio.Mixer.CreateBus("SmokeSynth", Audio.Mixer.Tracks);
        Audio.Mixer.Master.Volume.Value = 0.8;
        Audio.Mixer.Tracks.Balance.Value = -0.25;
        customBus.Frequency.Value = 1.1;

        using var track = Tracks.Get("smoke")
            ?? throw new InvalidOperationException("TrackStore failed to load in-memory WAV track under NativeAOT.");
        track.Looping = true;

        var clock = new AudioClock(track)
        {
            Offset = 10.0,
            Rate = 1.25
        };
        clock.Start();
        clock.ProcessFrame();

        var seeked = clock.Seek(60.0);
        clock.ProcessFrame();
        clock.Stop();
        clock.Reset();

        using var pcmSource = new SmokePcmAudioSource();
        using var pcmTrack = Audio.CreateTrack(pcmSource, "smoke-pcm", customBus, leaveOpen: false);
        pcmTrack.Start();
        var pcmSeeked = pcmTrack.Seek(100.0);
        pcmTrack.Stop();

        var sample = Samples.Get("sfx")
            ?? throw new InvalidOperationException("SampleStore failed to load in-memory WAV sample under NativeAOT.");
        using var ch1 = sample.Play();
        using var ch2 = sample.Play();

        if (!seeked
            || !pcmSeeked
            || track.Length <= 0.0
            || pcmTrack.Length <= 0.0
            || ch1 is null
            || ch2 is null
            || sample.ActiveChannelCount < 2)
        {
            throw new InvalidOperationException("Phase 9 Track/Sample/AudioClock/IPcmAudioSource check failed under NativeAOT.");
        }

        ch1.Stop();
        ch2.Stop();
        Verified = true;
    }

    private static byte[] createSmokeWavBytes(int sampleRate, int durationMs)
    {
        const short channels = 2;
        const short bits_per_sample = 16;
        var frameCount = (sampleRate * durationMs) / 1000;
        var dataBytes = frameCount * channels * (bits_per_sample / 8);
        var buffer = new byte[44 + dataBytes];
        var span = buffer.AsSpan();

        "RIFF"u8.CopyTo(span[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(4, 4), 36 + dataBytes);
        "WAVE"u8.CopyTo(span.Slice(8, 4));
        "fmt "u8.CopyTo(span.Slice(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(20, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(22, 2), channels);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(24, 4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(28, 4), sampleRate * channels * (bits_per_sample / 8));
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(32, 2), (short)(channels * (bits_per_sample / 8)));
        BinaryPrimitives.WriteInt16LittleEndian(span.Slice(34, 2), bits_per_sample);
        "data"u8.CopyTo(span.Slice(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(40, 4), dataBytes);

        for (var i = 0; i < frameCount; i++)
        {
            var sample = (short)Math.Round(Math.Sin(2.0 * Math.PI * 440.0 * i / sampleRate) * 10_000.0);
            var offset = 44 + (i * 4);
            BinaryPrimitives.WriteInt16LittleEndian(span.Slice(offset, 2), sample);
            BinaryPrimitives.WriteInt16LittleEndian(span.Slice(offset + 2, 2), sample);
        }

        return buffer;
    }
}
