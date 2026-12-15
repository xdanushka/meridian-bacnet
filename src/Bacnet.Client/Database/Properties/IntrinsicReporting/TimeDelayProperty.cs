using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// The number of seconds a value must remain beyond a threshold before an event
/// transition is confirmed. Prevents noise-induced false alarms.
/// ASHRAE 135-2020: Time_Delay (property 113)
/// </summary>
public class TimeDelayProperty : BacnetPropertyBase
{
    private uint _value;

    public TimeDelayProperty(BacnetObjectBase parent, uint defaultSeconds = 0)
        : base(BacnetPropertyIdentifier.TimeDelay, parent)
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
