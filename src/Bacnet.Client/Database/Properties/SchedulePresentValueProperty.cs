using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Present_Value property of a Schedule Object.
/// Unlike standard numeric present values, a Schedule's Present_Value can wrap any primitive BACnet value.
/// </summary>
public class SchedulePresentValueProperty : GenericBacnetProperty<BacnetValue>
{
    public SchedulePresentValueProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.PresentValue, parent, new BacnetValue(BacnetApplicationTags.Null, null))
    {
    }

    public SchedulePresentValueProperty(BacnetObjectBase parent, BacnetValue defaultValue)
        : base(BacnetPropertyIdentifier.PresentValue, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;

    public override BacnetApplicationTags ApplicationTag => _value.Tag;

    public override bool CanWrite()
    {
        var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
        return oos?.GetValue().RawValue is bool b && b;
    }

    public override BacnetValue GetValue() => _value;

    public override void SetValue(BacnetValue value)
    {
        _value = value;
    }

    public override string ToString()
    {
        return _value.RawValue?.ToString() ?? "null";
    }
}
