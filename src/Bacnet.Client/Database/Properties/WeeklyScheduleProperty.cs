using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Weekly_Schedule property of the Schedule Object.
/// </summary>
public class WeeklyScheduleProperty : GenericBacnetProperty<BacnetDailySchedule[]>
{
    public WeeklyScheduleProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.WeeklySchedule, parent, CreateEmptyWeeklySchedule())
    {
    }

    public WeeklyScheduleProperty(BacnetObjectBase parent, BacnetDailySchedule[] defaultValue)
        : base(BacnetPropertyIdentifier.WeeklySchedule, parent, defaultValue)
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of DailySchedule";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDailySchedule[] array && array.Length == 7)
            _value = array;
    }

    private static BacnetDailySchedule[] CreateEmptyWeeklySchedule()
    {
        var array = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
        {
            array[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        }
        return array;
    }

    public override string ToString()
    {
        if (_value == null) return "null";
        string[] days = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        return string.Join(" | ", _value.Select((s, i) => $"{days[i]}: {s}"));
    }
}
