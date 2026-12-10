using kajarlabs.Framework.Input;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.GoDino.Objects;
using kajarlabs.Framework.Samples.GoDino.Screens;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Tests;

[Collection("GoDinoHeadless")]
public sealed class GoDinoGameplayTests : IDisposable
{
    private readonly string userDataDir = Path.Combine(Path.GetTempPath(), $"kajarlabs-godino-test-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(userDataDir))
            Directory.Delete(userDataDir, recursive: true);
    }

    [Fact]
    public void TitleToPlayPauseMuteCollisionRestartAndHighScorePersistenceWorkEndToEnd()
    {
        static HostOptions createOptions(string path) => new()
        {
            Organization = "kajarlabs",
            Application = "GoDinoTests",
            UserDataPath = path,
            EnableConsoleLogging = false,
            EnableFileLogging = false,
        };

        var driver = new GameplayScriptDriver();

        using (var host = new HeadlessGameHost(createOptions(userDataDir)))
        using (var game = new GoDinoGame())
        {
            driver.Attach(host, game);
            host.Threads.Update.Scheduler.Add(() => game.Root.Add(driver));
            host.RunFrames(game, 14);

            Assert.Null(driver.Failure);
            Assert.True(driver.Completed);
            Assert.True(driver.SawAssetsLoaded);
            Assert.True(driver.ObservedScore > 0);
            Assert.True(driver.ObservedHighScore >= driver.ObservedScore);
        }

        // Reload in a fresh host pointing at the same UserDataPath to verify HighScore persistence.
        using (var secondHost = new HeadlessGameHost(createOptions(userDataDir)))
        using (var secondGame = new GoDinoGame())
        {
            secondHost.RunFrames(secondGame, 2);
            Assert.True(secondGame.HighScoreStore.HighScore >= driver.ObservedScore);
        }
    }

    private sealed class GameplayScriptDriver : Drawable
    {
        private HeadlessGameHost host = null!;
        private GoDinoGame game = null!;
        private PlayScreen? playScreen;
        private int step;

        public bool Completed { get; private set; }

        public bool SawAssetsLoaded { get; private set; }

        public int ObservedScore { get; private set; }

        public int ObservedHighScore { get; private set; }

        public Exception? Failure { get; private set; }

        public void Attach(HeadlessGameHost targetHost, GoDinoGame targetGame)
        {
            host = targetHost;
            game = targetGame;
        }

        protected override void Update()
        {
            base.Update();

            if (Failure is not null || Completed)
                return;

            try
            {
                step++;

                switch (step)
                {
                    case 1:
                        Assert.IsType<TitleScreen>(game.ScreenStack.CurrentScreen);
                        Assert.NotNull(game.Textures.Get("dino-sheet"));
                        Assert.NotNull(game.Textures.Get("obstacles-sheet"));
                        Assert.NotNull(game.Textures.Get("environment-sheet"));
                        Assert.NotNull(game.Textures.Get("parallax-desert"));
                        Assert.True(game.AudioController.HasLoadedAllAssets);
                        SawAssetsLoaded = true;

                        host.InjectKeyDown(Key.Space);
                        host.InjectKeyUp(Key.Space);
                        break;

                    case 3:
                        playScreen = Assert.IsType<PlayScreen>(game.ScreenStack.CurrentScreen);
                        Assert.Equal(PlayPhase.Running, playScreen.Phase);

                        host.InjectKeyDown(Key.P);
                        host.InjectKeyUp(Key.P);
                        break;

                    case 5:
                        Assert.NotNull(playScreen);
                        Assert.Equal(PlayPhase.Paused, playScreen.Phase);

                        host.InjectKeyDown(Key.P);
                        host.InjectKeyUp(Key.P);
                        break;

                    case 7:
                        Assert.NotNull(playScreen);
                        Assert.Equal(PlayPhase.Running, playScreen.Phase);

                        host.InjectKeyDown(Key.M);
                        host.InjectKeyUp(Key.M);
                        host.InjectKeyDown(Key.B);
                        host.InjectKeyUp(Key.B);
                        break;

                    case 8:
                        Assert.True(game.AudioController.IsMuted.Value);
                        Assert.False(game.AudioController.IsMusicEnabled.Value);

                        Assert.NotNull(playScreen);
                        for (var i = 0; i < 40; i++)
                            playScreen.StepSimulationForTest(0.03f);

                        Assert.True(playScreen.Score > 0);
                        ObservedScore = playScreen.Score;

                        playScreen.Spawner.SpawnObstacle(new CactusObstacle(CactusVariant.Small, DinoPlayer.DEFAULT_X, nightMode: false));
                        break;

                    case 9:
                        Assert.NotNull(playScreen);
                        playScreen.StepSimulationForTest(0.016f);

                        Assert.Equal(PlayPhase.GameOver, playScreen.Phase);
                        Assert.Equal(DinoState.Crashed, playScreen.Player.State);
                        ObservedHighScore = game.HighScoreStore.HighScore;
                        Assert.True(ObservedHighScore >= ObservedScore);

                        host.InjectKeyDown(Key.R);
                        host.InjectKeyUp(Key.R);
                        break;

                    case 11:
                        Assert.NotNull(playScreen);
                        Assert.Equal(PlayPhase.Running, playScreen.Phase);
                        Assert.Equal(0, playScreen.Score);
                        Assert.Equal(0, playScreen.Spawner.ActiveCount);
                        Completed = true;
                        break;
                }
            }
            catch (Exception ex)
            {
                Failure = ex;
            }
        }
    }
}
