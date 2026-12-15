using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class SystemStatusProperty : GenericBacnetProperty<BacnetDeviceStatus>
{
    public SystemStatusProperty(BacnetObjectBase parent, BacnetDeviceStatus defaultValue = BacnetDeviceStatus.Operational)
        : base(BacnetPropertyIdentifier.SystemStatus, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDeviceStatus status)
            _value = status;
        else
            _value = (BacnetDeviceStatus)Convert.ToUInt32(value.RawValue);
    }
}
