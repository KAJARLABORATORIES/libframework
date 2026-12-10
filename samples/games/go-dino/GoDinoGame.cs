using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Samples.GoDino.Audio;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Samples.GoDino.Input;
using kajarlabs.Framework.Samples.GoDino.Persistence;
using kajarlabs.Framework.Samples.GoDino.Screens;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.GoDino;

/// <summary>
/// Root <see cref="Game"/> for GO DINO!, registering embedded assets, audio controller,
/// 16:9 FHD scaling container, input bindings, and screen navigation stack.
/// </summary>
[Cached]
internal sealed partial class GoDinoGame : Game
{
    [Cached]
    private readonly DinoAudioController audioController = new();

    private readonly TimeSpan? autoExitAfter;
    private double elapsedRunMs;
    private bool exitRequested;

    public GoDinoGame(TimeSpan? autoExitAfter = null)
    {
        this.autoExitAfter = autoExitAfter;

        var embeddedAssets = new AssemblyResourceProvider(
            typeof(GoDinoGame).Assembly,
            "kajarlabs.Framework.Samples.GoDino.Assets");
        Resources.AddProvider(embeddedAssets, leaveOpen: false);
    }

    public HighScoreStore HighScoreStore { get; private set; } = null!;

    public ScreenStack ScreenStack { get; private set; } = null!;

    public AspectScaleContainer ScaleContainer { get; private set; } = null!;

    protected override void Load()
    {
        HighScoreStore = createAndLoadHighScoreStore();

        ScaleContainer = new AspectScaleContainer();
        ScreenStack = new ScreenStack(new TitleScreen());
        ScaleContainer.Add(ScreenStack);

        var keyBindings = new GoDinoKeyBindingContainer();
        keyBindings.Add(ScaleContainer);

        Root.AddRange([audioController, keyBindings]);
    }

    protected override void Update()
    {
        base.Update();

        if (autoExitAfter is not { } limit || exitRequested)
            return;

        elapsedRunMs += Root.ElapsedFrameTime;
        if (elapsedRunMs >= limit.TotalSeconds * 1000.0)
        {
            exitRequested = true;
            Exit();
        }
    }

    private HighScoreStore createAndLoadHighScoreStore()
    {
        var store = new HighScoreStore(Storage, Logger);
        store.Load();
        return store;
    }
}
