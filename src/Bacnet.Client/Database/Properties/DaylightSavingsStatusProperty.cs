using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Daylight_Savings_Status property of the Device Object.
/// </summary>
public class DaylightSavingsStatusProperty : GenericBacnetProperty<bool>
{
    public DaylightSavingsStatusProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.DaylightSavingsStatus, parent, TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.Now))
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable; // Configurable for testing DST behaviors
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.Boolean, _value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToBoolean(value.RawValue);
    }
}
