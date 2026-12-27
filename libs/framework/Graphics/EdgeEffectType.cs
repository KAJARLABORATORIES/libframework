namespace kajarlabs.Framework.Graphics;

/// <summary>
/// Specifies the visual style and blending mode of an analytical edge effect drawn around a composite container.
/// </summary>
public enum EdgeEffectType : byte
{
    /// <summary>
    /// No edge effect is drawn.
    /// </summary>
    None = 0,

    /// <summary>
    /// A soft drop shadow rendered using standard alpha blending (<see cref="BlendingParameters.ALPHA"/>).
    /// </summary>
    Shadow = 1,

    /// <summary>
    /// A soft outer glow rendered using additive blending (<see cref="BlendingParameters.ADDITIVE"/>).
    /// </summary>
    Glow = 2,
}
