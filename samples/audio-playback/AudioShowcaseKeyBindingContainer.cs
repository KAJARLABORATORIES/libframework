using kajarlabs.Framework.Input;

namespace kajarlabs.Framework.Samples.AudioPlayback;

internal enum AudioShowcaseAction
{
    TogglePlayPause,
    Restart,
    SeekBackward,
    SeekForward,
    ToggleLooping,
    DecreaseRate,
    IncreaseRate,
    DecreaseOffset,
    IncreaseOffset,
    CycleBus,
    IncreaseBusVolume,
    DecreaseBusVolume,
    PanLeft,
    PanRight,
    TriggerKick,
    TriggerSnare,
    TriggerChime,
    ToggleSynth,
    CycleSynthWaveform,
    Exit,
}

internal sealed class AudioShowcaseKeyBindingContainer
    : KeyBindingContainer<AudioShowcaseAction>, IKeyBindingHandler<AudioShowcaseAction>
{
    private readonly AudioPlaybackGame game;

    public AudioShowcaseKeyBindingContainer(AudioPlaybackGame game)
        : base(SimultaneousBindingMode.Unique)
    {
        this.game = game;
        KeyBindings =
        [
            new(new KeyCombination(Key.Space), AudioShowcaseAction.TogglePlayPause),
            new(new KeyCombination(Key.R), AudioShowcaseAction.Restart),
            new(new KeyCombination(Key.Left), AudioShowcaseAction.SeekBackward),
            new(new KeyCombination(Key.Right), AudioShowcaseAction.SeekForward),
            new(new KeyCombination(Key.L), AudioShowcaseAction.ToggleLooping),
            new(new KeyCombination(Key.BracketLeft), AudioShowcaseAction.DecreaseRate),
            new(new KeyCombination(Key.BracketRight), AudioShowcaseAction.IncreaseRate),
            new(new KeyCombination(Key.Minus), AudioShowcaseAction.DecreaseOffset),
            new(new KeyCombination(Key.Equals), AudioShowcaseAction.IncreaseOffset),
            new(new KeyCombination(Key.Tab), AudioShowcaseAction.CycleBus),
            new(new KeyCombination(Key.Up), AudioShowcaseAction.IncreaseBusVolume),
            new(new KeyCombination(Key.Down), AudioShowcaseAction.DecreaseBusVolume),
            new(new KeyCombination(Key.Comma), AudioShowcaseAction.PanLeft),
            new(new KeyCombination(Key.Period), AudioShowcaseAction.PanRight),
            new(new KeyCombination(Key.Number1), AudioShowcaseAction.TriggerKick),
            new(new KeyCombination(Key.Number2), AudioShowcaseAction.TriggerSnare),
            new(new KeyCombination(Key.Number3), AudioShowcaseAction.TriggerChime),
            new(new KeyCombination(Key.G), AudioShowcaseAction.ToggleSynth),
            new(new KeyCombination(Key.W), AudioShowcaseAction.CycleSynthWaveform),
            new(new KeyCombination(Key.Escape), AudioShowcaseAction.Exit),
        ];
    }

    public bool OnPressed(KeyBindingPressEvent<AudioShowcaseAction> e)
    {
        switch (e.Action)
        {
            case AudioShowcaseAction.TogglePlayPause:
                game.TogglePlayPause();
                return true;

            case AudioShowcaseAction.Restart:
                game.RestartTrack();
                return true;

            case AudioShowcaseAction.SeekBackward:
                game.SeekRelative(-1_000.0);
                return true;

            case AudioShowcaseAction.SeekForward:
                game.SeekRelative(1_000.0);
                return true;

            case AudioShowcaseAction.ToggleLooping:
                game.ToggleLooping();
                return true;

            case AudioShowcaseAction.DecreaseRate:
                game.AdjustRate(-0.25);
                return true;

            case AudioShowcaseAction.IncreaseRate:
                game.AdjustRate(0.25);
                return true;

            case AudioShowcaseAction.DecreaseOffset:
                game.AdjustOffset(-5.0);
                return true;

            case AudioShowcaseAction.IncreaseOffset:
                game.AdjustOffset(5.0);
                return true;

            case AudioShowcaseAction.CycleBus:
                game.CycleSelectedBus();
                return true;

            case AudioShowcaseAction.IncreaseBusVolume:
                game.AdjustSelectedBusVolume(0.1);
                return true;

            case AudioShowcaseAction.DecreaseBusVolume:
                game.AdjustSelectedBusVolume(-0.1);
                return true;

            case AudioShowcaseAction.PanLeft:
                game.AdjustSelectedBusBalance(-0.25);
                return true;

            case AudioShowcaseAction.PanRight:
                game.AdjustSelectedBusBalance(0.25);
                return true;

            case AudioShowcaseAction.TriggerKick:
                game.TriggerSfx(0);
                return true;

            case AudioShowcaseAction.TriggerSnare:
                game.TriggerSfx(1);
                return true;

            case AudioShowcaseAction.TriggerChime:
                game.TriggerSfx(2);
                return true;

            case AudioShowcaseAction.ToggleSynth:
                game.ToggleSynth();
                return true;

            case AudioShowcaseAction.CycleSynthWaveform:
                game.CycleSynthWaveform();
                return true;

            case AudioShowcaseAction.Exit:
                game.Exit();
                return true;

            default:
                return false;
        }
    }

    public void OnReleased(KeyBindingReleaseEvent<AudioShowcaseAction> e)
    {
    }
}
