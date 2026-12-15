using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Local_Time property of the Device Object.
/// </summary>
public class LocalTimeProperty : GenericBacnetProperty<BacnetTime>
{
    public LocalTimeProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.LocalTime, parent, default)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Time;

    public override BacnetValue GetValue()
    {
        DateTime dt = DateTime.Now;
        if (Parent is DeviceObject devObj)
        {
            dt = devObj.GetCurrentDeviceDateTime();
        }
        var bt = new BacnetTime((byte)dt.Hour, (byte)dt.Minute, (byte)dt.Second, (byte)(dt.Millisecond / 10));
        return new BacnetValue(BacnetApplicationTags.Time, bt);
    }

    public override void SetValue(BacnetValue value)
    {
        throw new InvalidOperationException("Local_Time is read-only. Use TimeSynchronization service to synchronize time.");
    }
}
