using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.Samples.GoDino.UI;

/// <summary>
/// Displays the high score, current distance score, speed multiplier, and audio status pills.
/// </summary>
internal sealed class ScoreHud : Container
{
    private readonly SpriteText highScoreLabel;
    private readonly SpriteText scoreLabel;
    private readonly SpriteText statusLabel;

    private int lastDisplayedScore = -1;
    private int lastDisplayedHighScore = -1;
    private int lastSpeedTenths = -1;

    public ScoreHud()
    {
        RelativeSizeAxes = Axes.X;
        Size = new Vector2(1f, 96f);
        Padding = new MarginPadding(left: 48f, top: 32f, right: 48f, bottom: 0f);

        statusLabel = new SpriteText
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Text = "SPD 1.0x  |  SFX ON [M]  |  BGM ON [B]  |  PAUSE [P]",
            Font = FontUsage.DEFAULT.With(size: 22f, weight: "SemiBold", fixedWidth: true),
            Color = Color4.FromRgba(0x1E293BFF),
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        var scoreContainer = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            AutoSizeAxes = Axes.Both,
        };

        highScoreLabel = new SpriteText
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Position = new Vector2(0f, 0f),
            Text = "HI 00000",
            Font = FontUsage.DEFAULT.With(size: 38f, weight: "Bold", fixedWidth: true),
            Color = Color4.FromRgba(0x334155FF),
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        scoreLabel = new SpriteText
        {
            Anchor = Anchor.TopLeft,
            Origin = Anchor.TopLeft,
            Position = new Vector2(225f, 0f),
            Text = "00000",
            Font = FontUsage.DEFAULT.With(size: 38f, weight: "Bold", fixedWidth: true),
            Color = Color4.FromRgba(0x0F172AFF),
            Shadow = true,
            ShadowOffset = new Vector2(1f, 2f),
        };

        scoreContainer.AddRange([highScoreLabel, scoreLabel]);
        AddRange([statusLabel, scoreContainer]);
    }

    public string ScoreText => scoreLabel.Text;

    public string HighScoreText => highScoreLabel.Text;

    public void SetScores(int score, int highScore)
    {
        if (score != lastDisplayedScore)
        {
            lastDisplayedScore = score;
            scoreLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{Math.Clamp(score, 0, 99999):D5}");
        }

        if (highScore != lastDisplayedHighScore)
        {
            lastDisplayedHighScore = highScore;
            highScoreLabel.Text = string.Create(CultureInfo.InvariantCulture, $"HI {Math.Clamp(highScore, 0, 99999):D5}");
        }
    }

    public void SetAudioAndSpeedStatus(float speedScale, bool isMuted, bool isMusicEnabled)
    {
        var tenths = (int)MathF.Round(speedScale * 10f);
        var stateKey = (tenths << 2) | (isMuted ? 2 : 0) | (isMusicEnabled ? 1 : 0);
        if (stateKey == lastSpeedTenths)
            return;

        lastSpeedTenths = stateKey;
        var sfxState = isMuted ? "MUTED" : "ON";
        var bgmState = isMuted || !isMusicEnabled ? "OFF" : "ON";
        statusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"SPD {tenths / 10f:F1}x  |  SFX {sfxState} [M]  |  BGM {bgmState} [B]  |  PAUSE [P]");
    }

    public void TriggerMilestoneFlash(int milestoneScore)
    {
        lastDisplayedScore = milestoneScore;
        scoreLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{Math.Clamp(milestoneScore, 0, 99999):D5}");
        scoreLabel.ClearTransforms();
        scoreLabel
            .FadeTo(0.15f, 90.0)
            .Then()
            .FadeTo(1f, 90.0)
            .Then()
            .FadeTo(0.15f, 90.0)
            .Then()
            .FadeTo(1f, 90.0)
            .Then()
            .FadeTo(0.15f, 90.0)
            .Then()
            .FadeTo(1f, 90.0);
    }

    public void SetNightMode(bool night)
    {
        scoreLabel.Color = night ? Color4.FromRgba(0xF8FAFCFF) : Color4.FromRgba(0x0F172AFF);
        highScoreLabel.Color = night ? Color4.FromRgba(0x94A3B8FF) : Color4.FromRgba(0x334155FF);
        statusLabel.Color = night ? Color4.FromRgba(0xCBD5E1FF) : Color4.FromRgba(0x1E293BFF);
    }
}
