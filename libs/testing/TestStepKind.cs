namespace kajarlabs.Framework.Testing;

/// <summary>
/// Categorizes the behavior of a <see cref="TestStep"/>.
/// </summary>
public enum TestStepKind
{
    /// <summary>
    /// A single-frame imperative action registered via <see cref="TestScene.AddStep"/>.
    /// </summary>
    Action,

    /// <summary>
    /// A single-frame assertion registered via <see cref="TestScene.AddAssert(string, System.Func{bool}, string?)"/>.
    /// </summary>
    Assert,

    /// <summary>
    /// A condition polled across frames until true or timed out, registered via <see cref="TestScene.AddUntilStep"/>.
    /// </summary>
    Until,

    /// <summary>
    /// A deterministic wait spanning a fixed number of update frames.
    /// </summary>
    WaitFrames,

    /// <summary>
    /// A clock-driven wait spanning a duration in milliseconds on <see cref="TestSceneClock"/>.
    /// </summary>
    WaitTime,

    /// <summary>
    /// An action repeated once per frame for a fixed number of iterations.
    /// </summary>
    Repeat,

    /// <summary>
    /// An interactive boolean toggle step exposed in visual test browsers.
    /// </summary>
    Toggle,

    /// <summary>
    /// An interactive numeric slider step exposed in visual test browsers.
    /// </summary>
    Slider,

    /// <summary>
    /// A cleanup step registered via <see cref="TestScene.AddTearDownStep"/> that runs after main steps finish or fail.
    /// </summary>
    TearDown,
}
