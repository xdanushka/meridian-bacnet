using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Indicates whether notifications from this object are treated as Alarms or Events.
/// ASHRAE 135-2020: Notify_Type (property 72)
/// </summary>
public class NotifyTypeProperty : BacnetPropertyBase
{
    private uint _value;

    public NotifyTypeProperty(BacnetObjectBase parent, BacnetNotifyType defaultValue = BacnetNotifyType.Alarm)
        : base(BacnetPropertyIdentifier.NotifyType, parent)
    {
        _value = (uint)defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public BacnetNotifyType Value => (BacnetNotifyType)_value;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u) _value = u;
        else if (value.RawValue is BacnetNotifyType n) _value = (uint)n;
        else _value = Convert.ToUInt32(value.RawValue);
    }

    public override string ToString() => Value.ToString();
}
