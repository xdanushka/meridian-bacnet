using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Tracks which event transitions have been acknowledged by an operator.
/// 3-bit BACnetEventTransitionBits: Bit0=OffNormal acked, Bit1=Fault acked, Bit2=Normal acked.
/// ASHRAE 135-2020: Acked_Transitions (property 0)
/// </summary>
public class AckedTransitionsProperty : BacnetPropertyBase, IBitStringProperty
{
    private BacnetBitString _value;

    public AckedTransitionsProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.AckedTransitions, parent)
    {
        // All transitions considered acknowledged initially (nothing pending)
        _value = BacnetBitString.FromBits(new[] { true, true, true });
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public bool OffNormalAcked => _value[0];
    public bool FaultAcked     => _value[1];
    public bool NormalAcked    => _value[2];

    /// <summary>Clears the acked bit for a given transition slot (0=OffNormal, 1=Fault, 2=Normal).</summary>
    public void SetUnacknowledged(int transitionIndex)
    {
        _value = _value.WithBitCleared(transitionIndex);
    }

    /// <summary>Sets the acked bit for a given transition slot (0=OffNormal, 1=Fault, 2=Normal).</summary>
    public void SetAcknowledged(int transitionIndex)
    {
        _value = _value.WithBitSet(transitionIndex);
    }

    public override BacnetValue GetValue() => new(BacnetApplicationTags.BitString, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBitString bs) _value = bs;
    }

    public string[] GetBitNames() => new[] { "OffNormal", "Fault", "Normal" };

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
