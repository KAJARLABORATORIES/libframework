using kajarlabs.Framework.Bindables;

namespace kajarlabs.Framework.Audio;

/// <summary>
/// Base class for audio components exposing hierarchical reactive <see cref="Volume"/>, <see cref="Balance"/>,
/// and <see cref="Frequency"/> adjustments.
/// </summary>
public abstract class AdjustableAudioComponent
{
    /// <summary>
    /// The minimum supported frequency (playback rate / pitch) multiplier.
    /// </summary>
    public const double MIN_FREQUENCY = 0.05;

    /// <summary>
    /// The maximum supported frequency (playback rate / pitch) multiplier.
    /// </summary>
    public const double MAX_FREQUENCY = 4.0;

    private readonly Lock hierarchyLock = new();
    private readonly List<AdjustableAudioComponent> children = [];

    private AdjustableAudioComponent? parent;
    private double aggregateVolume = 1.0;
    private double aggregateBalance;
    private double aggregateFrequency = 1.0;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdjustableAudioComponent"/> class.
    /// </summary>
    protected AdjustableAudioComponent()
    {
        Volume = new BindableNumber<double>(1.0)
        {
            MinValue = 0.0,
            MaxValue = 1.0,
        };

        Balance = new BindableNumber<double>(0.0)
        {
            MinValue = -1.0,
            MaxValue = 1.0,
        };

        Frequency = new BindableNumber<double>(1.0)
        {
            MinValue = MIN_FREQUENCY,
            MaxValue = MAX_FREQUENCY,
        };

        Volume.ValueChanged += onLocalAdjustmentChanged;
        Balance.ValueChanged += onLocalAdjustmentChanged;
        Frequency.ValueChanged += onLocalAdjustmentChanged;
    }

    /// <summary>
    /// Gets the local volume adjustment in the range <c>[0.0, 1.0]</c>. Combined multiplicatively down the hierarchy.
    /// </summary>
    public BindableNumber<double> Volume { get; }

    /// <summary>
    /// Gets the local stereo balance (pan) adjustment in the range <c>[-1.0, 1.0]</c>, where <c>-1.0</c> is hard left,
    /// <c>0.0</c> is center, and <c>1.0</c> is hard right. Combined additively and clamped down the hierarchy.
    /// </summary>
    public BindableNumber<double> Balance { get; }

    /// <summary>
    /// Gets the local playback frequency (rate / pitch) multiplier in the range <c>[0.05, 4.0]</c>.
    /// Combined multiplicatively down the hierarchy.
    /// </summary>
    public BindableNumber<double> Frequency { get; }

    /// <summary>
    /// Gets the effective aggregated volume across this component and all ancestor buses.
    /// </summary>
    public double AggregateVolume => Volatile.Read(ref aggregateVolume);

    /// <summary>
    /// Gets the effective aggregated stereo balance across this component and all ancestor buses.
    /// </summary>
    public double AggregateBalance => Volatile.Read(ref aggregateBalance);

    /// <summary>
    /// Gets the effective aggregated frequency multiplier across this component and all ancestor buses.
    /// </summary>
    public double AggregateFrequency => Volatile.Read(ref aggregateFrequency);

    internal AdjustableAudioComponent? ParentAdjustment => Volatile.Read(ref parent);

    /// <summary>
    /// Called whenever local or inherited audio adjustments change.
    /// </summary>
    protected virtual void OnAdjustmentsChanged()
    {
    }

    internal void AttachToParent(AdjustableAudioComponent? newParent)
    {
        var previous = Interlocked.Exchange(ref parent, newParent);

        if (ReferenceEquals(previous, newParent))
            return;

        previous?.removeChild(this);
        newParent?.addChild(this);
        recomputeAggregatesAndPropagate(notifySelf: true);
    }

    internal void DetachAdjustments()
    {
        Volume.ValueChanged -= onLocalAdjustmentChanged;
        Balance.ValueChanged -= onLocalAdjustmentChanged;
        Frequency.ValueChanged -= onLocalAdjustmentChanged;

        var previous = Interlocked.Exchange(ref parent, null);
        previous?.removeChild(this);

        lock (hierarchyLock)
            children.Clear();
    }

    private void addChild(AdjustableAudioComponent child)
    {
        lock (hierarchyLock)
        {
            if (!children.Contains(child))
                children.Add(child);
        }
    }

    private void removeChild(AdjustableAudioComponent child)
    {
        lock (hierarchyLock)
            children.Remove(child);
    }

    private void onLocalAdjustmentChanged(ValueChangedEvent<double> _)
        => recomputeAggregatesAndPropagate(notifySelf: true);

    private void recomputeAggregatesAndPropagate(bool notifySelf)
    {
        var currentParent = Volatile.Read(ref parent);
        var parentVol = currentParent?.AggregateVolume ?? 1.0;
        var parentBal = currentParent?.AggregateBalance ?? 0.0;
        var parentFreq = currentParent?.AggregateFrequency ?? 1.0;

        var newVol = Math.Clamp(parentVol * Volume.Value, 0.0, 1.0);
        var newBal = Math.Clamp(parentBal + Balance.Value, -1.0, 1.0);
        var newFreq = Math.Clamp(parentFreq * Frequency.Value, MIN_FREQUENCY, MAX_FREQUENCY);

        Volatile.Write(ref aggregateVolume, newVol);
        Volatile.Write(ref aggregateBalance, newBal);
        Volatile.Write(ref aggregateFrequency, newFreq);

        if (notifySelf)
            OnAdjustmentsChanged();

        lock (hierarchyLock)
        {
            for (var i = 0; i < children.Count; i++)
                children[i].recomputeAggregatesAndPropagate(notifySelf: true);
        }
    }
}
