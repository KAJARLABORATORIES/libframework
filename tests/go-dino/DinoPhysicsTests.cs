using kajarlabs.Framework.IO.Resources;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Samples.GoDino.Objects;

namespace kajarlabs.Framework.Samples.GoDino.Tests;

[Collection("GoDinoHeadless")]
public sealed class DinoPhysicsTests
{
    [Fact]
    public void JumpAscendsAndReturnsToGroundAndEarlyReleaseLowersPeak()
    {
        using var host = new HeadlessGameHost();
        using var game = new PhysicsTestGame();
        host.RunFrames(game, 2);

        var dino = game.Dino;
        dino.StartRunning();

        var fullPeakY = measurePeakY(dino, releaseAfterFrames: 60);
        dino.Reset(startRunning: true);
        var shortHopPeakY = measurePeakY(dino, releaseAfterFrames: 3);

        Assert.True(fullPeakY < DinoPlayer.GROUND_TOP_Y - 120f);
        Assert.True(shortHopPeakY > fullPeakY + 20f);
        Assert.True(dino.IsGrounded);
        Assert.Equal(DinoState.Running, dino.State);
    }

    [Fact]
    public void DuckingShrinksHitboxToClearMidAltitudePterodactyl()
    {
        using var host = new HeadlessGameHost();
        using var game = new PhysicsTestGame();
        host.RunFrames(game, 2);

        var dino = game.Dino;
        dino.StartRunning();
        var midPtero = new PterodactylObstacle(PterodactylAltitude.Mid, DinoPlayer.DEFAULT_X + 20f, nightMode: false);
        game.Root.Add(midPtero);
        host.RunFrames(game, 1);

        var standingHitbox = dino.Hitbox;
        Assert.True(midPtero.Hitbox.Intersects(standingHitbox));

        dino.SetDucking(true);
        var duckingHitbox = dino.Hitbox;

        Assert.Equal(DinoState.Ducking, dino.State);
        Assert.True(duckingHitbox.Height < standingHitbox.Height);
        Assert.False(midPtero.Hitbox.Intersects(duckingHitbox));
    }

    private static float measurePeakY(DinoPlayer dino, int releaseAfterFrames)
    {
        Assert.True(dino.TryJump());
        var minY = dino.Y;

        for (var i = 0; i < 120; i++)
        {
            if (i == releaseAfterFrames)
                dino.ReleaseJump();

            dino.Step(1f / 60f, 1f);
            if (dino.Y < minY)
                minY = dino.Y;

            if (dino.IsGrounded && i > 2)
                break;
        }

        return minY;
    }

    private sealed class PhysicsTestGame : Game
    {
        public PhysicsTestGame()
        {
            var embeddedAssets = new AssemblyResourceProvider(
                typeof(GoDinoGame).Assembly,
                "kajarlabs.Framework.Samples.GoDino.Assets");
            Resources.AddProvider(embeddedAssets, leaveOpen: false);
        }

        public DinoPlayer Dino { get; private set; } = null!;

        protected override void Load()
        {
            Dino = new DinoPlayer();
            Root.Add(Dino);
        }
    }
}
