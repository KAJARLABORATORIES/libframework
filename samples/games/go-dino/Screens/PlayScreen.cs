using System.Numerics;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Samples.GoDino.Input;
using kajarlabs.Framework.Samples.GoDino.Objects;
using kajarlabs.Framework.Samples.GoDino.UI;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI.Screens;

namespace kajarlabs.Framework.Samples.GoDino.Screens;

internal enum PlayPhase
{
    Running = 0,
    Paused = 1,
    GameOver = 2,
}

/// <summary>
/// Active endless-runner gameplay screen coordinating physics, parallax desert layers,
/// particles, obstacles, scoring, Day/Night cycle, and overlays.
/// </summary>
internal sealed partial class PlayScreen : DinoScreen, IKeyBindingHandler<GoDinoAction>
{
    public const float BASE_WORLD_SPEED = 780f;
    public const float MAX_WORLD_SPEED = 1780f;
    public const float SPEED_ACCEL_PER_SECOND = 22f;
    public const int DAY_NIGHT_SCORE_INTERVAL = 700;

    private Container worldContainer = null!;
    private DayNightBackdrop backdrop = null!;
    private ParallaxDesertLayer desert = null!;
    private ParallaxCloudLayer clouds = null!;
    private ScrollingGround ground = null!;
    private DustParticleSystem particles = null!;
    private PauseOverlay pauseOverlay = null!;
    private GameOverOverlay gameOverOverlay = null!;

    private float distanceScore;
    private int lastMilestoneHundred;
    private float shakeTimer;

    public PlayPhase Phase { get; private set; } = PlayPhase.Running;

    public int Score => (int)distanceScore;

    public float WorldSpeed { get; private set; } = BASE_WORLD_SPEED;

    public bool IsNightMode { get; private set; }

    public DinoPlayer Player { get; private set; } = null!;

    public ObstacleSpawner Spawner { get; private set; } = null!;

    public ScoreHud Hud { get; private set; } = null!;

    public override bool HandlePositionalInput => true;

    protected override void Load()
    {
        base.Load();

        worldContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

        backdrop = new DayNightBackdrop();
        desert = new ParallaxDesertLayer();
        clouds = new ParallaxCloudLayer();
        ground = new ScrollingGround();
        particles = new DustParticleSystem();
        Spawner = new ObstacleSpawner();
        Player = new DinoPlayer();
        Hud = new ScoreHud();
        pauseOverlay = new PauseOverlay(ResumeRun, RestartRun, returnToTitle);
        gameOverOverlay = new GameOverOverlay(RestartRun, returnToTitle);

        worldContainer.AddRange([backdrop, desert, clouds, ground, particles, Spawner, Player]);
        AddRange([worldContainer, Hud, pauseOverlay, gameOverOverlay]);
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        beginFreshRun(immediateVisuals: true);
    }

    public override void OnEntering(ScreenTransitionEvent e)
    {
        base.OnEntering(e);
        AudioController.SetMusicActive(true);
    }

    public override bool OnExiting(ScreenTransitionEvent e)
    {
        AudioController.SetMusicActive(false);
        returnToTitleCleanup();
        return base.OnExiting(e);
    }

    protected override void Update()
    {
        base.Update();

        if (!IsCurrentScreen())
            return;

        var deltaSeconds = (float)Math.Clamp(ElapsedFrameTime / 1000.0, 0.0, 0.05);

        if (Phase == PlayPhase.Running && deltaSeconds > 0f)
            stepSimulation(deltaSeconds);
        else if (Phase == PlayPhase.GameOver && deltaSeconds > 0f)
            particles.Step(deltaSeconds, 0f);

        updateScreenShake(deltaSeconds);

        var displayedBest = Math.Max(Score, HighScoreStore.HighScore);
        Hud.SetScores(Score, displayedBest);
        Hud.SetAudioAndSpeedStatus(
            WorldSpeed / BASE_WORLD_SPEED,
            AudioController.IsMuted.Value,
            AudioController.IsMusicEnabled.Value);
    }

    public void StepSimulationForTest(float deltaSeconds)
    {
        if (Phase == PlayPhase.Running)
            stepSimulation(deltaSeconds);
    }

    public void RestartRun()
    {
        beginFreshRun(immediateVisuals: false);
        AudioController.SetMusicActive(true);
    }

    public void PauseRun()
    {
        if (Phase != PlayPhase.Running)
            return;

        Phase = PlayPhase.Paused;
        AudioController.SetMusicActive(false);
        pauseOverlay.Show();
    }

    public void ResumeRun()
    {
        if (Phase != PlayPhase.Paused)
            return;

        Phase = PlayPhase.Running;
        AudioController.SetMusicActive(true);
        pauseOverlay.Hide();
    }

    public bool OnPressed(KeyBindingPressEvent<GoDinoAction> e)
    {
        if (!IsCurrentScreen())
            return false;

        switch (e.Action)
        {
            case GoDinoAction.Jump:
                if (Phase == PlayPhase.Running)
                {
                    if (Player.TryJump())
                    {
                        AudioController.PlayJump();
                        particles.EmitJumpOrLandBurst(Player.FeetPosition, IsNightMode);
                    }
                }
                else if (Phase == PlayPhase.GameOver)
                {
                    RestartRun();
                }

                return true;

            case GoDinoAction.Duck:
                if (Phase == PlayPhase.Running)
                    Player.SetDucking(true);
                return true;

            case GoDinoAction.Pause:
                if (Phase == PlayPhase.Running)
                    PauseRun();
                else if (Phase == PlayPhase.Paused)
                    ResumeRun();
                return true;

            case GoDinoAction.Restart:
                if (Phase is PlayPhase.Paused or PlayPhase.GameOver)
                {
                    RestartRun();
                    return true;
                }

                return false;

            case GoDinoAction.ToggleMute:
                AudioController.ToggleMute();
                return true;

            case GoDinoAction.ToggleMusic:
                AudioController.ToggleMusic();
                return true;

            default:
                return false;
        }
    }

    public void OnReleased(KeyBindingReleaseEvent<GoDinoAction> e)
    {
        switch (e.Action)
        {
            case GoDinoAction.Jump:
                Player.ReleaseJump();
                break;

            case GoDinoAction.Duck:
                Player.SetDucking(false);
                break;
        }
    }

    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left || !IsCurrentScreen())
            return base.OnMouseDown(e);

        if (Phase == PlayPhase.Running)
        {
            if (Player.TryJump())
            {
                AudioController.PlayJump();
                particles.EmitJumpOrLandBurst(Player.FeetPosition, IsNightMode);
            }

            return true;
        }

        return base.OnMouseDown(e);
    }

    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button == MouseButton.Left)
            Player.ReleaseJump();

        return base.OnMouseUp(e);
    }

    private void stepSimulation(float deltaSeconds)
    {
        WorldSpeed = MathF.Min(MAX_WORLD_SPEED, WorldSpeed + (SPEED_ACCEL_PER_SECOND * deltaSeconds));
        var speedScale = WorldSpeed / BASE_WORLD_SPEED;

        backdrop.Step(deltaSeconds, WorldSpeed);
        desert.Step(deltaSeconds, WorldSpeed);
        clouds.Step(deltaSeconds, WorldSpeed);
        ground.Step(deltaSeconds, WorldSpeed);
        Player.Step(deltaSeconds, speedScale);

        if (Player.JustLanded)
            particles.EmitJumpOrLandBurst(Player.FeetPosition, IsNightMode);
        else if (Player.JustStepped)
            particles.EmitFootstep(Player.FeetPosition, IsNightMode);

        particles.Step(deltaSeconds, WorldSpeed);
        Spawner.Step(deltaSeconds, WorldSpeed, Score);

        distanceScore += WorldSpeed * 0.015f * deltaSeconds;
        var currentScore = Score;

        var currentHundred = currentScore / 100;
        if (currentHundred > lastMilestoneHundred && currentHundred > 0)
        {
            lastMilestoneHundred = currentHundred;
            AudioController.PlayMilestone();
            Hud.TriggerMilestoneFlash(currentHundred * 100);
        }

        var shouldBeNight = (currentScore / DAY_NIGHT_SCORE_INTERVAL) % 2 == 1;
        if (shouldBeNight != IsNightMode)
            applyNightMode(shouldBeNight, immediate: false);

        if (Spawner.CheckCollision(Player.Hitbox))
            triggerGameOver();
    }

    private void beginFreshRun(bool immediateVisuals)
    {
        Phase = PlayPhase.Running;
        WorldSpeed = BASE_WORLD_SPEED;
        distanceScore = 0f;
        lastMilestoneHundred = 0;
        shakeTimer = 0f;
        worldContainer.Position = Vector2.Zero;

        Spawner.Reset();
        desert.Reset();
        ground.Reset();
        clouds.Reset();
        particles.Reset();
        Player.Reset(startRunning: true);

        pauseOverlay.Hide(immediate: true);
        gameOverOverlay.Hide(immediate: true);

        applyNightMode(false, immediate: immediateVisuals);
        Hud.SetScores(0, HighScoreStore.HighScore);
    }

    private void triggerGameOver()
    {
        Phase = PlayPhase.GameOver;
        shakeTimer = 0.24f;
        Player.Crash();
        particles.EmitCrashBurst(Player.Hitbox.Center);
        AudioController.SetMusicActive(false);
        AudioController.PlayGameOver();

        var finalScore = Score;
        var isNewRecord = HighScoreStore.TrySave(finalScore);
        Hud.SetScores(finalScore, HighScoreStore.HighScore);
        gameOverOverlay.Show(finalScore, HighScoreStore.HighScore, isNewRecord);
    }

    private void updateScreenShake(float deltaSeconds)
    {
        if (shakeTimer <= 0f)
            return;

        shakeTimer = MathF.Max(0f, shakeTimer - deltaSeconds);
        if (shakeTimer <= 0f)
        {
            worldContainer.Position = Vector2.Zero;
            return;
        }

        var strength = (shakeTimer / 0.24f) * 14f;
        var phase = shakeTimer * 95f;
        worldContainer.Position = new Vector2(MathF.Sin(phase) * strength, MathF.Cos(phase * 1.3f) * strength * 0.6f);
    }

    private void applyNightMode(bool night, bool immediate)
    {
        IsNightMode = night;
        backdrop.SetNightMode(night, immediate);
        desert.SetNightMode(night);
        clouds.SetNightMode(night);
        ground.SetNightMode(night);
        Player.SetNightMode(night);
        Spawner.SetNightMode(night);
        Hud.SetNightMode(night);
    }

    private void returnToTitle()
    {
        returnToTitleCleanup();
        Exit();
    }

    private void returnToTitleCleanup()
    {
        AudioController.SetMusicActive(false);
    }
}
