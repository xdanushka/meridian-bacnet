using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// A separate time delay specifically for transitions back to Normal.
/// Allows a longer settle time before clearing the alarm state.
/// ASHRAE 135-2020: Time_Delay_Normal (property 356)
/// </summary>
public class TimeDelayNormalProperty : BacnetPropertyBase
{
    private uint _value;

    public TimeDelayNormalProperty(BacnetObjectBase parent, uint defaultSeconds = 0)
        : base(BacnetPropertyIdentifier.TimeDelayNormal, parent)
    {
        _value = defaultSeconds;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public uint Seconds { get => _value; set => _value = value; }

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u) _value = u;
        else _value = Convert.ToUInt32(value.RawValue);
    }
}
