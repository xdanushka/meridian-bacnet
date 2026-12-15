using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Controls which event transitions generate outgoing notifications.
/// 3-bit BACnetEventTransitionBits: Bit0=ToOffNormal, Bit1=ToFault, Bit2=ToNormal.
/// ASHRAE 135-2020: Event_Enable (property 35)
/// </summary>
public class EventEnableProperty : BacnetPropertyBase, IBitStringProperty
{
    private BacnetBitString _value;

    public EventEnableProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EventEnable, parent)
    {
        // Default: all three transitions enabled
        _value = BacnetBitString.FromBits(new[] { true, true, true });
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public bool ToOffNormal => _value[0];
    public bool ToFault     => _value[1];
    public bool ToNormal    => _value[2];

    public override BacnetValue GetValue() => new(BacnetApplicationTags.BitString, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBitString bs) _value = bs;
    }

    public string[] GetBitNames() => new[] { "To-OffNormal", "To-Fault", "To-Normal" };

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
