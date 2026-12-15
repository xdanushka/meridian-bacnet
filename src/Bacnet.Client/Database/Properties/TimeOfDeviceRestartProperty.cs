using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Time_Of_Device_Restart property of the Device Object.
/// </summary>
public class TimeOfDeviceRestartProperty : GenericBacnetProperty<BacnetTimeStamp>
{
    public TimeOfDeviceRestartProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.TimeOfDeviceRestart, parent, new BacnetTimeStamp(BacnetDateTime.FromDateTime(DateTime.Now)))
    {
    }

    public TimeOfDeviceRestartProperty(BacnetObjectBase parent, BacnetTimeStamp defaultValue)
        : base(BacnetPropertyIdentifier.TimeOfDeviceRestart, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.DateTime;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.DateTime, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetTimeStamp ts)
            _value = ts;
        else if (value.RawValue is BacnetDateTime dt)
            _value = new BacnetTimeStamp(dt);
        else if (value.RawValue is DateTime dotnetDt)
            _value = new BacnetTimeStamp(BacnetDateTime.FromDateTime(dotnetDt));
    }

    public override string ToString()
    {
        return _value.ToString();
    }
}
