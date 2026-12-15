using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class LoggingTypeProperty : GenericBacnetProperty<BacnetLoggingType>
{
    public LoggingTypeProperty(BacnetObjectBase parent, BacnetLoggingType defaultValue = BacnetLoggingType.Polled)
        : base(BacnetPropertyIdentifier.LoggingType, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        _value = (BacnetLoggingType)Convert.ToUInt32(value.RawValue);
    }
}
