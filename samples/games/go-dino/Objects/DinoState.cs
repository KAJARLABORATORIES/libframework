namespace kajarlabs.Framework.Samples.GoDino.Objects;

/// <summary>
/// Represents the current animation and physical posture state of <see cref="DinoPlayer"/>.
/// </summary>
internal enum DinoState
{
    Idle = 0,
    Running = 1,
    Jumping = 2,
    Ducking = 3,
    Crashed = 4,
}
