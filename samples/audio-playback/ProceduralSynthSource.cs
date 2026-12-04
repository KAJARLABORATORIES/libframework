using kajarlabs.Framework.Audio;

namespace kajarlabs.Framework.Samples.AudioPlayback;

internal enum SynthWaveform
{
    Sine = 0,
    Triangle = 1,
    Square = 2,
}

/// <summary>
/// Lock-free procedural <see cref="IPcmAudioSource"/> generating an arpeggiated stereo synth waveform
/// at 32 kHz (exercising native resampling and the custom PCM pull contract).
/// </summary>
internal sealed class ProceduralSynthSource : IPcmAudioSource
{
    private static readonly float[] chord_frequencies = [220.0f, 261.626f, 329.628f, 391.995f];

    private int waveform = (int)SynthWaveform.Sine;
    private double phase;
    private long sampleCursor;

    public int SampleRate => 32_000;

    public int ChannelCount => 2;

    public bool CanSeek => true;

    public long LengthInFrames => -1;

    public SynthWaveform Waveform
    {
        get => (SynthWaveform)Volatile.Read(ref waveform);
        set => Volatile.Write(ref waveform, (int)value);
    }

    public int ReadFrames(Span<float> destination)
    {
        var frameCount = destination.Length / ChannelCount;
        if (frameCount <= 0)
            return 0;

        var currentWaveform = Waveform;
        var currentPhase = phase;
        var cursor = sampleCursor;
        var stepLengthFrames = SampleRate / 4; // 250 ms arpeggio steps

        for (var i = 0; i < frameCount; i++)
        {
            var noteIndex = (int)((cursor / stepLengthFrames) % chord_frequencies.Length);
            var stepPos = (cursor % stepLengthFrames) / (double)stepLengthFrames;
            var freq = chord_frequencies[noteIndex];

            var env = (float)(Math.Min(1.0, stepPos * 40.0) * Math.Exp(-stepPos * 3.5));
            var raw = evaluateWaveform(currentWaveform, currentPhase) * env * 0.22f;

            // Gentle stereo movement across notes.
            var pan = (noteIndex & 1) == 0 ? -0.35f : 0.35f;
            var left = raw * (1f - MathF.Max(0f, pan));
            var right = raw * (1f + MathF.Min(0f, pan));

            var offset = i * 2;
            destination[offset] = left;
            destination[offset + 1] = right;

            currentPhase += freq / SampleRate;
            if (currentPhase >= 1.0)
                currentPhase -= Math.Floor(currentPhase);

            cursor++;
        }

        phase = currentPhase;
        sampleCursor = cursor;
        return frameCount;
    }

    public bool Seek(long frameIndex)
    {
        if (frameIndex < 0)
            return false;

        sampleCursor = frameIndex;
        phase = 0.0;
        return true;
    }

    public void Dispose()
    {
    }

    private static float evaluateWaveform(SynthWaveform type, double normalizedPhase)
    {
        return type switch
        {
            SynthWaveform.Triangle => (float)(1.0 - (4.0 * Math.Abs(normalizedPhase - 0.5))),
            SynthWaveform.Square => normalizedPhase < 0.5 ? 0.55f : -0.55f,
            _ => MathF.Sin((float)(2.0 * Math.PI * normalizedPhase)),
        };
    }
}
