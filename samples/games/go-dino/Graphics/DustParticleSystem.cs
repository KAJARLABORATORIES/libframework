using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Graphics;

/// <summary>
/// Pre-allocated zero-GC sand and impact particle system for footsteps, jumps, landings, and crashes.
/// </summary>
internal sealed class DustParticleSystem : Container
{
    private const int pool_size = 48;

    private readonly ParticleSlot[] pool = new ParticleSlot[pool_size];
    private readonly Random random = new(1337);
    private int nextSlot;

    public DustParticleSystem()
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;

        for (var i = 0; i < pool_size; i++)
        {
            var box = new Box
            {
                Origin = Anchor.Centre,
                Size = new Vector2(8f, 8f),
                Alpha = 0f,
            };
            pool[i] = new ParticleSlot { Visual = box };
            Add(box);
        }
    }

    public void EmitFootstep(Vector2 feetPosition, bool nightMode)
    {
        var color = nightMode ? Color4.FromRgba(0x8FA2C4FF) : Color4.FromRgba(0xE8BA78FF);
        spawn(
            feetPosition + new Vector2(-12f, -4f),
            new Vector2(-140f - ((float)random.NextDouble() * 90f), -45f - ((float)random.NextDouble() * 45f)),
            size: 7f,
            lifetime: 0.28f,
            color);
    }

    public void EmitJumpOrLandBurst(Vector2 feetPosition, bool nightMode)
    {
        var color = nightMode ? Color4.FromRgba(0x9CB0D4FF) : Color4.FromRgba(0xF0C886FF);
        for (var i = 0; i < 6; i++)
        {
            var vx = -180f + ((float)random.NextDouble() * 280f);
            var vy = -90f - ((float)random.NextDouble() * 140f);
            var size = 6f + ((float)random.NextDouble() * 5f);
            spawn(feetPosition + new Vector2((i - 2.5f) * 8f, -4f), new Vector2(vx, vy), size, 0.36f, color);
        }
    }

    public void EmitCrashBurst(Vector2 centerPosition)
    {
        for (var i = 0; i < 14; i++)
        {
            var angle = ((float)i / 14f) * MathF.Tau;
            var speed = 160f + ((float)random.NextDouble() * 220f);
            var vel = new Vector2(MathF.Cos(angle) * speed, (MathF.Sin(angle) * speed) - 120f);
            var color = (i & 1) == 0 ? Color4.FromRgba(0xF59E0BFF) : Color4.FromRgba(0xEF4444FF);
            spawn(centerPosition, vel, 10f, 0.55f, color);
        }
    }

    public void Step(float deltaSeconds, float worldSpeed)
    {
        for (var i = 0; i < pool_size; i++)
        {
            ref var slot = ref pool[i];
            if (!slot.Active)
                continue;

            slot.Age += deltaSeconds;
            if (slot.Age >= slot.Lifetime)
            {
                slot.Active = false;
                slot.Visual.Alpha = 0f;
                continue;
            }

            slot.Velocity.Y += 560f * deltaSeconds;
            slot.Visual.X += (slot.Velocity.X - (worldSpeed * 0.35f)) * deltaSeconds;
            slot.Visual.Y += slot.Velocity.Y * deltaSeconds;

            var progress = slot.Age / slot.Lifetime;
            slot.Visual.Alpha = 1f - progress;
            slot.Visual.Scale = new Vector2(1f - (progress * 0.45f));
        }
    }

    public void Reset()
    {
        for (var i = 0; i < pool_size; i++)
        {
            pool[i].Active = false;
            pool[i].Visual.Alpha = 0f;
        }
    }

    private void spawn(Vector2 position, Vector2 velocity, float size, float lifetime, Color4 color)
    {
        ref var slot = ref pool[nextSlot];
        nextSlot = (nextSlot + 1) % pool_size;

        slot.Active = true;
        slot.Age = 0f;
        slot.Lifetime = lifetime;
        slot.Velocity = velocity;
        slot.Visual.Position = position;
        slot.Visual.Size = new Vector2(size);
        slot.Visual.Scale = Vector2.One;
        slot.Visual.Color = color;
        slot.Visual.Alpha = 1f;
    }

    private struct ParticleSlot
    {
        public Box Visual;
        public Vector2 Velocity;
        public float Age;
        public float Lifetime;
        public bool Active;
    }
}
