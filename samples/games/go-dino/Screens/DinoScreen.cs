using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.GoDino.Audio;
using kajarlabs.Framework.Samples.GoDino.Persistence;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.GoDino.Screens;

/// <summary>
/// Base screen providing compile-time resolved game services for GO DINO! screens.
/// </summary>
internal abstract partial class DinoScreen : Screen
{
    [Resolved]
    protected GoDinoGame Game { get; private set; } = null!;

    [Resolved]
    protected DinoAudioController AudioController { get; private set; } = null!;

    [Resolved]
    protected GameHost Host { get; private set; } = null!;

    protected HighScoreStore HighScoreStore => Game.HighScoreStore;
}
