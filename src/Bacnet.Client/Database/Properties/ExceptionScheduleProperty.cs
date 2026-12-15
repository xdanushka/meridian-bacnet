using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Exception_Schedule property of the Schedule Object.
/// </summary>
public class ExceptionScheduleProperty : GenericBacnetProperty<BacnetSpecialEvent[]>
{
    public ExceptionScheduleProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.ExceptionSchedule, parent, Array.Empty<BacnetSpecialEvent>())
    {
    }

    public ExceptionScheduleProperty(BacnetObjectBase parent, BacnetSpecialEvent[] defaultValue)
        : base(BacnetPropertyIdentifier.ExceptionSchedule, parent, defaultValue)
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of SpecialEvent";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetSpecialEvent[] array)
            _value = array;
    }

    public override string ToString()
    {
        if (_value == null || _value.Length == 0) return "[]";
        return string.Join("; ", _value.Select(e => e.ToString()));
    }
}
