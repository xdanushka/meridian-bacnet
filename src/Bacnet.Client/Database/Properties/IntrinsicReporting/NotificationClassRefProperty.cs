using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// References the instance number of the Notification Class object that routes
/// alarm/event notifications from this object to its recipients.
/// ASHRAE 135-2020: Notification_Class (property 17)
/// </summary>
public class NotificationClassRefProperty : BacnetPropertyBase
{
    private uint _value;

    public NotificationClassRefProperty(BacnetObjectBase parent, uint defaultValue = 1)
        : base(BacnetPropertyIdentifier.NotificationClass, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public uint Value { get => _value; set => _value = value; }

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u) _value = u;
        else _value = Convert.ToUInt32(value.RawValue);
    }
}
