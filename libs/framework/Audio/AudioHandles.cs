using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Audio;

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioBusHandle : IEquatable<AudioBusHandle>
{
    public static AudioBusHandle Invalid => default;

    public AudioBusHandle(nint value)
    {
        Value = value;
    }

    public nint Value { get; }

    public bool IsValid => Value != 0;

    public bool Equals(AudioBusHandle other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is AudioBusHandle other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(AudioBusHandle left, AudioBusHandle right) => left.Equals(right);

    public static bool operator !=(AudioBusHandle left, AudioBusHandle right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioTrackHandle : IEquatable<AudioTrackHandle>
{
    public static AudioTrackHandle Invalid => default;

    public AudioTrackHandle(nint value)
    {
        Value = value;
    }

    public nint Value { get; }

    public bool IsValid => Value != 0;

    public bool Equals(AudioTrackHandle other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is AudioTrackHandle other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(AudioTrackHandle left, AudioTrackHandle right) => left.Equals(right);

    public static bool operator !=(AudioTrackHandle left, AudioTrackHandle right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioSampleHandle : IEquatable<AudioSampleHandle>
{
    public static AudioSampleHandle Invalid => default;

    public AudioSampleHandle(nint value)
    {
        Value = value;
    }

    public nint Value { get; }

    public bool IsValid => Value != 0;

    public bool Equals(AudioSampleHandle other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is AudioSampleHandle other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(AudioSampleHandle left, AudioSampleHandle right) => left.Equals(right);

    public static bool operator !=(AudioSampleHandle left, AudioSampleHandle right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioChannelHandle : IEquatable<AudioChannelHandle>
{
    public static AudioChannelHandle Invalid => default;

    public AudioChannelHandle(nint value)
    {
        Value = value;
    }

    public nint Value { get; }

    public bool IsValid => Value != 0;

    public bool Equals(AudioChannelHandle other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is AudioChannelHandle other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(AudioChannelHandle left, AudioChannelHandle right) => left.Equals(right);

    public static bool operator !=(AudioChannelHandle left, AudioChannelHandle right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioDeviceInfo : IEquatable<AudioDeviceInfo>
{
    public AudioDeviceInfo(int sampleRate, int channels, int periodFrames)
    {
        SampleRate = sampleRate;
        Channels = channels;
        PeriodFrames = periodFrames;
    }

    public int SampleRate { get; }

    public int Channels { get; }

    public int PeriodFrames { get; }

    public bool Equals(AudioDeviceInfo other)
        => SampleRate == other.SampleRate
           && Channels == other.Channels
           && PeriodFrames == other.PeriodFrames;

    public override bool Equals(object? obj) => obj is AudioDeviceInfo other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SampleRate, Channels, PeriodFrames);

    public static bool operator ==(AudioDeviceInfo left, AudioDeviceInfo right) => left.Equals(right);

    public static bool operator !=(AudioDeviceInfo left, AudioDeviceInfo right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct AudioTrackCursorState : IEquatable<AudioTrackCursorState>
{
    public AudioTrackCursorState(long frame, long lengthInFrames, int sampleRate, bool isPlaying, bool atEnd)
    {
        Frame = frame;
        LengthInFrames = lengthInFrames;
        SampleRate = sampleRate;
        IsPlaying = isPlaying;
        AtEnd = atEnd;
    }

    public long Frame { get; }

    public long LengthInFrames { get; }

    public int SampleRate { get; }

    public bool IsPlaying { get; }

    public bool AtEnd { get; }

    public bool Equals(AudioTrackCursorState other)
        => Frame == other.Frame
           && LengthInFrames == other.LengthInFrames
           && SampleRate == other.SampleRate
           && IsPlaying == other.IsPlaying
           && AtEnd == other.AtEnd;

    public override bool Equals(object? obj) => obj is AudioTrackCursorState other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Frame, LengthInFrames, SampleRate, IsPlaying, AtEnd);

    public static bool operator ==(AudioTrackCursorState left, AudioTrackCursorState right) => left.Equals(right);

    public static bool operator !=(AudioTrackCursorState left, AudioTrackCursorState right) => !left.Equals(right);
}
