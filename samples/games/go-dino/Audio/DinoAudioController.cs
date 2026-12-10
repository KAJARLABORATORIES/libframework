using kajarlabs.Framework.Audio;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Audio;

/// <summary>
/// Manages embedded SFX samples and the looping desert music track via <see cref="AudioManager"/>.
/// </summary>
internal sealed partial class DinoAudioController : Drawable
{
    [Resolved]
    private AudioManager audio { get; set; } = null!;

    [Resolved]
    private ISampleStore samples { get; set; } = null!;

    [Resolved]
    private ITrackStore tracks { get; set; } = null!;

    private Sample? jumpSample;
    private Sample? milestoneSample;
    private Sample? gameOverSample;
    private Track? musicTrack;
    private bool musicShouldPlay;

    public BindableBool IsMuted { get; } = new(false);

    public BindableBool IsMusicEnabled { get; } = new(true);

    public bool HasLoadedAllAssets { get; private set; }

    protected override void Load()
    {
        base.Load();

        jumpSample = samples.Get("jump");
        milestoneSample = samples.Get("milestone");
        gameOverSample = samples.Get("gameover");

        musicTrack = tracks.Get("desert-loop");
        if (musicTrack is not null)
        {
            musicTrack.Looping = true;
            musicTrack.Volume.Value = 0.45;
        }

        HasLoadedAllAssets = jumpSample is not null
            && milestoneSample is not null
            && gameOverSample is not null
            && musicTrack is not null;

        IsMuted.BindValueChanged(onMuteChanged, runOnceImmediately: true);
        IsMusicEnabled.BindValueChanged(onMusicEnabledChanged, runOnceImmediately: true);
    }

    public void PlayJump() => playIfReady(jumpSample);

    public void PlayMilestone() => playIfReady(milestoneSample);

    public void PlayGameOver() => playIfReady(gameOverSample);

    private static void playIfReady(Sample? sample)
    {
        if (sample is { IsDisposed: false })
            sample.Play();
    }

    public void SetMusicActive(bool active)
    {
        musicShouldPlay = active;
        syncMusicPlayback();
    }

    public void ToggleMute() => IsMuted.Toggle();

    public void ToggleMusic() => IsMusicEnabled.Toggle();

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing)
        {
            musicTrack?.Stop();
            musicTrack?.Dispose();
            musicTrack = null;
        }

        base.Dispose(isDisposing);
    }

    private void onMuteChanged(ValueChangedEvent<bool> e)
        => audio.Mixer.Master.Volume.Value = e.NewValue ? 0.0 : 1.0;

    private void onMusicEnabledChanged(ValueChangedEvent<bool> e)
        => syncMusicPlayback();

    private void syncMusicPlayback()
    {
        if (musicTrack is null || musicTrack.IsDisposed)
            return;

        if (musicShouldPlay && IsMusicEnabled.Value)
        {
            if (!musicTrack.IsRunning)
                musicTrack.Start();
        }
        else
        {
            if (musicTrack.IsRunning)
                musicTrack.Stop();
        }
    }
}
