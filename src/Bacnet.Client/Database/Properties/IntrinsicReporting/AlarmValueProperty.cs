using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// The specific binary state value (Active or Inactive) that is considered to be
/// an "in alarm" condition. When Present_Value equals this value, the object
/// transitions to Offnormal EventState (ChangeOfState algorithm).
/// ASHRAE 135-2020: Alarm_Value (property 6)
/// </summary>
public class AlarmValueProperty : BacnetPropertyBase
{
    private uint _value;

    public AlarmValueProperty(BacnetObjectBase parent, BacnetBinaryPV defaultValue = BacnetBinaryPV.Active)
        : base(BacnetPropertyIdentifier.AlarmValue, parent)
    {
        _value = (uint)defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public BacnetBinaryPV Value => (BacnetBinaryPV)_value;

    public bool IsInAlarm(BacnetBinaryPV presentValue) => presentValue == Value;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u) _value = u;
        else if (value.RawValue is BacnetBinaryPV pv) _value = (uint)pv;
        else _value = Convert.ToUInt32(value.RawValue);
    }

    public override string ToString() => Value.ToString();
}
// Note: BinaryIntrinsicReportingProperties.cs contained only this single class,
// which has now been moved to the IntrinsicReporting namespace folder.
