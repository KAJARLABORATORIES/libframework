using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;

namespace kajarlabs.Framework.Samples.GoDino.Objects;

/// <summary>
/// Base class for horizontally scrolling obstacles with an axis-aligned hitbox.
/// </summary>
internal abstract class Obstacle : Container
{
    public abstract RectangleF Hitbox { get; }

    public virtual bool IsOffScreen => X + Width < -40f;

    public virtual void Step(float deltaSeconds, float worldSpeed)
        => X -= worldSpeed * deltaSeconds;

    public abstract void SetNightMode(bool night);
}
