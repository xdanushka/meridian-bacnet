using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Date_List property of the Calendar Object.
/// </summary>
public class DateListProperty : GenericBacnetProperty<BacnetCalendarEntry[]>
{
    public DateListProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.DateList, parent, Array.Empty<BacnetCalendarEntry>())
    {
    }

    public DateListProperty(BacnetObjectBase parent, BacnetCalendarEntry[] defaultValue)
        : base(BacnetPropertyIdentifier.DateList, parent, defaultValue)
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    /// <summary>Friendly display name shown in the property table.</summary>
    public override string PropertyType => "Array of CalendarEntry";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetCalendarEntry[] array)
            _value = array;
    }

    public override string ToString()
    {
        if (_value == null || _value.Length == 0) return "[]";
        return string.Join("; ", _value.Select(e => e.ToString()));
    }
}
