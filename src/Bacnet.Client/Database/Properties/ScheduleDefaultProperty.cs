using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Schedule_Default property of the Schedule Object.
/// </summary>
public class ScheduleDefaultProperty : GenericBacnetProperty<BacnetValue>
{
    public ScheduleDefaultProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.ScheduleDefault, parent, new BacnetValue(BacnetApplicationTags.Null, null))
    {
    }

    public ScheduleDefaultProperty(BacnetObjectBase parent, BacnetValue defaultValue)
        : base(BacnetPropertyIdentifier.ScheduleDefault, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    
    // The application tag matches the wrapped default value's tag
    public override BacnetApplicationTags ApplicationTag => _value.Tag;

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
