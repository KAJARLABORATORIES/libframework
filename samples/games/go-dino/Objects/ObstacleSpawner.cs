using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Samples.GoDino.Graphics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Objects;

/// <summary>
/// Spawns and updates cactus and pterodactyl obstacles with speed-scaled fair spacing.
/// </summary>
internal sealed class ObstacleSpawner : Container
{
    public const int PTERODACTYL_UNLOCK_SCORE = 250;

    private readonly Random random;
    private readonly List<Obstacle> activeObstacles = [];

    private float distanceUntilNextSpawn = 640f;
    private bool nightMode;

    public ObstacleSpawner(Random? random = null)
    {
        this.random = random ?? Random.Shared;
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
    }

    public int ActiveCount => activeObstacles.Count;

    public void SetNightMode(bool night)
    {
        nightMode = night;

        for (var i = 0; i < activeObstacles.Count; i++)
            activeObstacles[i].SetNightMode(night);
    }

    public void SpawnObstacle(Obstacle obstacle)
    {
        ArgumentNullException.ThrowIfNull(obstacle);
        obstacle.SetNightMode(nightMode);
        activeObstacles.Add(obstacle);
        Add(obstacle);
    }

    public void Step(float deltaSeconds, float worldSpeed, int currentScore)
    {
        var travel = worldSpeed * deltaSeconds;
        distanceUntilNextSpawn -= travel;

        for (var i = activeObstacles.Count - 1; i >= 0; i--)
        {
            var obstacle = activeObstacles[i];
            obstacle.Step(deltaSeconds, worldSpeed);

            if (obstacle.IsOffScreen)
            {
                activeObstacles.RemoveAt(i);
                Remove(obstacle, disposeImmediately: true);
            }
        }

        if (distanceUntilNextSpawn <= 0f)
        {
            spawnNext(worldSpeed, currentScore);
        }
    }

    public bool CheckCollision(in RectangleF playerHitbox)
    {
        for (var i = 0; i < activeObstacles.Count; i++)
        {
            if (activeObstacles[i].Hitbox.Intersects(playerHitbox))
                return true;
        }

        return false;
    }

    public void Reset()
    {
        for (var i = activeObstacles.Count - 1; i >= 0; i--)
        {
            Remove(activeObstacles[i], disposeImmediately: true);
        }

        activeObstacles.Clear();
        distanceUntilNextSpawn = 580f;
    }

    private void spawnNext(float worldSpeed, int currentScore)
    {
        const float spawn_x = AspectScaleContainer.DEFAULT_VIRTUAL_WIDTH + 60f;

        Obstacle next;
        if (currentScore >= PTERODACTYL_UNLOCK_SCORE && random.NextDouble() < 0.30)
        {
            var altitude = (PterodactylAltitude)random.Next(0, 3);
            next = new PterodactylObstacle(altitude, spawn_x, nightMode);
        }
        else
        {
            var variant = (CactusVariant)random.Next(0, 3);
            next = new CactusObstacle(variant, spawn_x, nightMode);
        }

        SpawnObstacle(next);

        // Guarantee minimum reaction + landing clearance proportional to current world speed.
        var minGap = 520f + (worldSpeed * 0.42f);
        var maxGap = minGap + 420f + (worldSpeed * 0.25f);
        distanceUntilNextSpawn = minGap + ((float)random.NextDouble() * (maxGap - minGap));
    }
}
