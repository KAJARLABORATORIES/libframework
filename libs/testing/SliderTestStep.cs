using System.Globalization;
using System.Numerics;
using kajarlabs.Framework.Timing;

namespace kajarlabs.Framework.Testing;

/// <summary>
/// Non-generic abstraction over a numeric slider step, enabling AOT-safe inspection and interaction
/// in visual test browsers without runtime reflection.
/// </summary>
public abstract class SliderTestStep : TestStep
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SliderTestStep"/> class.
    /// </summary>
    protected internal SliderTestStep(string description)
        : base(description, TestStepKind.Slider)
    {
    }

    /// <summary>
    /// Occurs whenever the slider value changes, passing <see cref="ValueAsDouble"/>.
    /// </summary>
    public event Action<double>? ValueChanged;

    /// <summary>
    /// Gets the minimum bound converted to <see cref="double"/>.
    /// </summary>
    public abstract double MinAsDouble { get; }

    /// <summary>
    /// Gets the maximum bound converted to <see cref="double"/>.
    /// </summary>
    public abstract double MaxAsDouble { get; }

    /// <summary>
    /// Gets the default value converted to <see cref="double"/>.
    /// </summary>
    public abstract double DefaultAsDouble { get; }

    /// <summary>
    /// Gets the current value converted to <see cref="double"/>.
    /// </summary>
    public abstract double ValueAsDouble { get; }

    /// <summary>
    /// Gets the current position normalized to <c>[0, 1]</c>.
    /// </summary>
    public double NormalizedValue
    {
        get
        {
            var span = MaxAsDouble - MinAsDouble;
            return span <= 0 ? 0.0 : Math.Clamp((ValueAsDouble - MinAsDouble) / span, 0.0, 1.0);
        }
    }

    /// <summary>
    /// Gets a culture-invariant string representation of the current value for UI display.
    /// </summary>
    public abstract string FormattedValue { get; }

    /// <summary>
    /// Sets the slider value from a normalized position in <c>[0, 1]</c> and invokes the step callback.
    /// </summary>
    public abstract void SetNormalizedValue(double normalized);

    /// <summary>
    /// Adjusts the slider value by <paramref name="delta"/> and invokes the step callback.
    /// </summary>
    public abstract void StepBy(double delta);

    /// <summary>
    /// Restores the default value without marking the step as completed.
    /// </summary>
    internal abstract void ResetValueOnly();

    /// <summary>
    /// Raises <see cref="ValueChanged"/> after a value update.
    /// </summary>
    protected void NotifyValueChanged(double newValue)
        => ValueChanged?.Invoke(newValue);
}

internal sealed class SliderTestStep<T> : SliderTestStep
    where T : struct, INumber<T>
{
    private readonly T min;
    private readonly T max;
    private readonly T defaultValue;
    private readonly Action<T> onValueChanged;

    private T value;

    public SliderTestStep(string description, T min, T max, T defaultValue, Action<T> onValueChanged)
        : base(description)
    {
        ArgumentNullException.ThrowIfNull(onValueChanged);

        if (min > max)
            throw new ArgumentOutOfRangeException(nameof(min), min, "Slider minimum cannot exceed maximum.");

        this.min = min;
        this.max = max;
        this.defaultValue = T.Clamp(defaultValue, min, max);
        this.onValueChanged = onValueChanged;
        value = this.defaultValue;
    }

    public override double MinAsDouble => double.CreateSaturating(min);

    public override double MaxAsDouble => double.CreateSaturating(max);

    public override double DefaultAsDouble => double.CreateSaturating(defaultValue);

    public override double ValueAsDouble => double.CreateSaturating(value);

    public override string FormattedValue => isIntegerType()
        ? value.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty
        : ValueAsDouble.ToString("0.##", CultureInfo.InvariantCulture);

    public override void SetNormalizedValue(double normalized)
    {
        var clamped = double.IsFinite(normalized) ? Math.Clamp(normalized, 0.0, 1.0) : 0.0;
        var minD = MinAsDouble;
        var maxD = MaxAsDouble;
        var raw = minD + ((maxD - minD) * clamped);

        setTypedValue(convertFromDouble(raw));
    }

    public override void StepBy(double delta)
    {
        if (!double.IsFinite(delta))
            return;

        setTypedValue(convertFromDouble(ValueAsDouble + delta));
    }

    internal override void ResetValueOnly()
    {
        value = defaultValue;
    }

    internal override bool ExecuteFrame(IClock sceneClock, double elapsedStepWallMs, int stepFrameCount)
    {
        setTypedValue(value);
        return true;
    }

    internal override void Reset()
    {
        base.Reset();
        value = defaultValue;
    }

    private void setTypedValue(T newValue)
    {
        value = T.Clamp(newValue, min, max);
        onValueChanged(value);
        NotifyValueChanged(ValueAsDouble);
    }

    private static T convertFromDouble(double raw)
    {
        if (isIntegerType())
            raw = Math.Round(raw, MidpointRounding.AwayFromZero);

        return T.CreateSaturating(raw);
    }

    private static bool isIntegerType()
        => typeof(T) == typeof(byte)
           || typeof(T) == typeof(sbyte)
           || typeof(T) == typeof(short)
           || typeof(T) == typeof(ushort)
           || typeof(T) == typeof(int)
           || typeof(T) == typeof(uint)
           || typeof(T) == typeof(long)
           || typeof(T) == typeof(ulong)
           || typeof(T) == typeof(nint)
           || typeof(T) == typeof(nuint);
}
