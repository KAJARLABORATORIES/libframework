using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Samples.GoDino.Input;
using kajarlabs.Framework.Samples.GoDino.Objects;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;
using kajarlabs.Framework.UI;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.GoDino.Screens;

/// <summary>
/// Landing screen displaying the GO DINO! banner, persisted high score, and start controls.
/// </summary>
internal sealed partial class TitleScreen : DinoScreen, IKeyBindingHandler<GoDinoAction>
{
    private SpriteText bestScoreLabel = null!;
    private SpriteText audioStatusLabel = null!;

    protected override void Load()
    {
        base.Load();

        var backdrop = new DayNightBackdrop();
        var desert = new ParallaxDesertLayer();
        var clouds = new ParallaxCloudLayer();
        var ground = new ScrollingGround();
        var previewDino = new DinoPlayer();

        var heroCard = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Y = -120f,
            Width = 1000f,
            AutoSizeAxes = Axes.Y,
        };

        var flow = new FillFlowContainer
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Direction = FillDirection.Vertical,
            Width = 1000f,
            AutoSizeAxes = Axes.Y,
            Spacing = new Vector2(0f, 18f),
        };

        var titleLabel = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "G O   D I N O !",
            Font = FontUsage.DEFAULT.With(size: 84f, weight: "Bold"),
            Color = Color4.FromRgba(0x0F172AFF),
            Shadow = true,
            ShadowOffset = new Vector2(2f, 4f),
        };

        var subtitleLabel = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "Chrome Dino-inspired 16:9 Endless Runner",
            Font = FontUsage.DEFAULT.With(size: 26f, weight: "SemiBold"),
            Color = Color4.FromRgba(0x1E293BFF),
        };

        bestScoreLabel = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = "BEST 00000",
            Font = FontUsage.DEFAULT.With(size: 30f, weight: "Bold", fixedWidth: true),
            Color = Color4.FromRgba(0x0F4C81FF),
        };

        var startButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(360f, 60f),
            Text = "Start Run [Space / Enter]",
            Font = FontUsage.DEFAULT.With(size: 24f, weight: "Bold"),
            BackgroundColor = Color4.FromRgba(0x238636FF),
            HoverColor = Color4.FromRgba(0x2EA043FF),
            PressedColor = Color4.FromRgba(0x196C2EFF),
            Action = startRun,
        };

        var quitButton = new Button
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(260f, 48f),
            Text = "Quit",
            Font = FontUsage.DEFAULT.With(size: 20f, weight: "SemiBold"),
            BackgroundColor = Color4.FromRgba(0x30363DFF),
            HoverColor = Color4.FromRgba(0x484F58FF),
            PressedColor = Color4.FromRgba(0x21262DFF),
            Action = () => Host.Exit(),
        };

        audioStatusLabel = new SpriteText
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Text = string.Empty,
            Font = FontUsage.DEFAULT.With(size: 20f, fixedWidth: true),
            Color = Color4.FromRgba(0x57606AFF),
        };

        var controlsHint = new SpriteText
        {
            Anchor = Anchor.BottomCentre,
            Origin = Anchor.BottomCentre,
            Y = -42f,
            Text = "Jump: Space / Up / W / Click   |   Duck / Fast-Fall: Down / S   |   Pause: P / Esc   |   SFX: M   |   Music: B",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold"),
            Color = Color4.FromRgba(0xFEF3C7FF),
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        flow.AddRange([titleLabel, subtitleLabel, bestScoreLabel, startButton, quitButton, audioStatusLabel]);
        heroCard.Add(flow);

        AddRange([backdrop, desert, clouds, ground, previewDino, heroCard, controlsHint]);

        refreshSummary();
    }

    public override void OnResuming(ScreenTransitionEvent e)
    {
        base.OnResuming(e);
        AudioController.SetMusicActive(false);
        refreshSummary();
    }

    public bool OnPressed(KeyBindingPressEvent<GoDinoAction> e)
    {
        if (!IsCurrentScreen())
            return false;

        switch (e.Action)
        {
            case GoDinoAction.Jump:
            case GoDinoAction.Restart:
                startRun();
                return true;

            case GoDinoAction.ToggleMute:
                AudioController.ToggleMute();
                refreshSummary();
                return true;

            case GoDinoAction.ToggleMusic:
                AudioController.ToggleMusic();
                refreshSummary();
                return true;

            default:
                return false;
        }
    }

    public void OnReleased(KeyBindingReleaseEvent<GoDinoAction> e)
    {
    }

    private void startRun()
        => Push(new PlayScreen());

    private void refreshSummary()
    {
        bestScoreLabel?.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"BEST {Math.Clamp(HighScoreStore.HighScore, 0, 99999):D5}");

        if (audioStatusLabel is not null)
        {
            var sfx = AudioController.IsMuted.Value ? "MUTED" : "ON";
            var bgm = AudioController.IsMuted.Value || !AudioController.IsMusicEnabled.Value ? "OFF" : "ON";
            audioStatusLabel.Text = $"SFX: {sfx} [M]   |   Music: {bgm} [B]";
        }
    }
}
