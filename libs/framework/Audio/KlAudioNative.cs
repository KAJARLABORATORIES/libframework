using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace kajarlabs.Framework.Audio;

internal enum KlAudioResult
{
    Ok = 0,
    InvalidArg = 1,
    NoDevice = 2,
    Decode = 3,
    OutOfMemory = 4,
    Backend = 5,
}

internal static unsafe partial class KlAudioNative
{
    internal const string LIBRARY_NAME = "kl_audio";
    internal const int EXPECTED_ABI_VERSION = 1;

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_abi_version")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int AbiVersion();

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_engine_create")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult EngineCreate(
        uint sampleRate,
        uint channels,
        uint periodFrames,
        int noDevice,
        out nint outEngine);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_engine_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void EngineDestroy(nint engine);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_engine_get_info")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult EngineGetInfo(
        nint engine,
        out uint outSampleRate,
        out uint outChannels,
        out uint outPeriodFrames);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_engine_read_pcm_frames")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult EngineReadPcmFrames(
        nint engine,
        float* outFrames,
        ulong frameCount,
        out ulong outFramesRead);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_bus_create")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult BusCreate(nint engine, nint parentBus, out nint outBus);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_bus_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void BusDestroy(nint bus);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_bus_set_volume")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult BusSetVolume(nint bus, float volume);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_bus_set_pan")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult BusSetPan(nint bus, float pan);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_bus_set_pitch")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult BusSetPitch(nint bus, float pitch);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_create_from_memory")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackCreateFromMemory(
        nint engine,
        nint bus,
        byte* data,
        nuint dataSize,
        out nint outTrack);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_create_from_pcm_source")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackCreateFromPcmSource(
        nint engine,
        nint bus,
        uint sampleRate,
        uint channels,
        long lengthFrames,
        delegate* unmanaged[Cdecl]<nint, float*, ulong, ulong> readCallback,
        delegate* unmanaged[Cdecl]<nint, long, int> seekCallback,
        nint userData,
        out nint outTrack);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void TrackDestroy(nint track);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_start")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackStart(nint track);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_stop")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackStop(nint track);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_seek_pcm")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackSeekPcm(nint track, ulong frameIndex);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_get_cursor_state")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackGetCursorState(
        nint track,
        out ulong outFrame,
        out long outLengthFrames,
        out uint outSampleRate,
        out int outIsPlaying,
        out int outAtEnd);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_set_looping")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackSetLooping(nint track, int looping);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_set_volume")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackSetVolume(nint track, float volume);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_set_pan")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackSetPan(nint track, float pan);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_track_set_pitch")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult TrackSetPitch(nint track, float pitch);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_sample_create_from_memory")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult SampleCreateFromMemory(
        byte* data,
        nuint dataSize,
        out nint outSample);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_sample_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void SampleDestroy(nint sample);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_sample_get_info")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult SampleGetInfo(
        nint sample,
        out ulong outFrameCount,
        out uint outSampleRate,
        out uint outChannels);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_sample_play")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult SamplePlay(
        nint engine,
        nint sample,
        nint bus,
        float volume,
        float pan,
        float pitch,
        out nint outChannel);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ChannelDestroy(nint channel);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_stop")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult ChannelStop(nint channel);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_is_playing")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial int ChannelIsPlaying(nint channel);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_set_volume")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult ChannelSetVolume(nint channel, float volume);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_set_pan")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult ChannelSetPan(nint channel, float pan);

    [LibraryImport(LIBRARY_NAME, EntryPoint = "kl_audio_channel_set_pitch")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial KlAudioResult ChannelSetPitch(nint channel, float pitch);
}
