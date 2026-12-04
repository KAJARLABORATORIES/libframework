namespace kajarlabs.Framework.Audio;

internal interface IAudioBackend : IDisposable
{
    bool IsInitialized { get; }

    bool Initialize();

    void Shutdown();

    void Update(double elapsedMilliseconds);

    AudioDeviceInfo GetDeviceInfo();

    AudioBusHandle CreateBus(AudioBusHandle parentBus);

    void DestroyBus(AudioBusHandle bus);

    void SetBusVolume(AudioBusHandle bus, float volume);

    void SetBusPan(AudioBusHandle bus, float pan);

    void SetBusPitch(AudioBusHandle bus, float pitch);

    AudioTrackHandle CreateTrackFromMemory(AudioBusHandle bus, ReadOnlySpan<byte> encodedData);

    AudioTrackHandle CreateTrackFromPcmSource(AudioBusHandle bus, IPcmAudioSource source);

    void DestroyTrack(AudioTrackHandle track);

    void StartTrack(AudioTrackHandle track);

    void StopTrack(AudioTrackHandle track);

    bool SeekTrackPcm(AudioTrackHandle track, long frameIndex);

    AudioTrackCursorState GetTrackCursorState(AudioTrackHandle track);

    void SetTrackLooping(AudioTrackHandle track, bool looping);

    void SetTrackVolume(AudioTrackHandle track, float volume);

    void SetTrackPan(AudioTrackHandle track, float pan);

    void SetTrackPitch(AudioTrackHandle track, float pitch);

    AudioSampleHandle CreateSampleFromMemory(ReadOnlySpan<byte> encodedData);

    void DestroySample(AudioSampleHandle sample);

    AudioChannelHandle PlaySample(AudioSampleHandle sample, AudioBusHandle bus, float volume, float pan, float pitch);

    void DestroyChannel(AudioChannelHandle channel);

    void StopChannel(AudioChannelHandle channel);

    bool IsChannelPlaying(AudioChannelHandle channel);

    void SetChannelVolume(AudioChannelHandle channel, float volume);

    void SetChannelPan(AudioChannelHandle channel, float pan);

    void SetChannelPitch(AudioChannelHandle channel, float pitch);
}
