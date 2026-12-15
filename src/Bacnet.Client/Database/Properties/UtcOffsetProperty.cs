using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the UTC_Offset property of the Device Object.
/// </summary>
public class UtcOffsetProperty : GenericBacnetProperty<int>
{
    public UtcOffsetProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.UtcOffset, parent, GetDefaultStandardOffset())
    {
    }

    private static int GetDefaultStandardOffset()
    {
        var offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
        var val = -(int)offset.TotalMinutes;
        if (TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.UtcNow))
        {
            val += 60;
        }
        return val;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.SignedInt;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.SignedInt, (long)_value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToInt32(value.RawValue);
    }
}
