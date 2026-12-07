using kajarlabs.Framework.Bindables;

namespace kajarlabs.Framework.UI;

/// <summary>
/// Defines a reactive UI control that exposes a bindable <see cref="Current"/> value.
/// </summary>
/// <typeparam name="T">The type of value held by the control.</typeparam>
public interface IHasCurrentValue<T>
{
    /// <summary>
    /// Gets or sets the bindable holding the control's current value.
    /// </summary>
    Bindable<T> Current { get; set; }
}
