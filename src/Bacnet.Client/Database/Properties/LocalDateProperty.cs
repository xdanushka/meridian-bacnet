using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Local_Date property of the Device Object.
/// </summary>
public class LocalDateProperty : GenericBacnetProperty<BacnetDate>
{
    public LocalDateProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.LocalDate, parent, default)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Date;

    public override BacnetValue GetValue()
    {
        DateTime dt = DateTime.Now;
        if (Parent is DeviceObject devObj)
        {
            dt = devObj.GetCurrentDeviceDateTime();
        }
        // BACnet year is years since 1900. Day of week is 1 (Monday) to 7 (Sunday).
        byte year = (byte)(dt.Year - 1900);
        byte month = (byte)dt.Month;
        byte day = (byte)dt.Day;
        byte dayOfWeek = (byte)dt.DayOfWeek;
        if (dayOfWeek == 0) dayOfWeek = 7; // Sunday is 7 in BACnet
        var bd = new BacnetDate(year, month, day, dayOfWeek);
        return new BacnetValue(BacnetApplicationTags.Date, bd);
    }

    public override void SetValue(BacnetValue value)
    {
        throw new InvalidOperationException("Local_Date is read-only. Use TimeSynchronization service to synchronize date.");
    }
}
