using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class BinaryRelinquishDefaultProperty : GenericBacnetProperty<BacnetBinaryPV>
{
    public BinaryRelinquishDefaultProperty(BacnetObjectBase parent, BacnetBinaryPV defaultValue = BacnetBinaryPV.Inactive)
        : base(BacnetPropertyIdentifier.RelinquishDefault, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBinaryPV pv)
            _value = pv;
        else
            _value = (BacnetBinaryPV)Convert.ToUInt16(value.RawValue);
    }
}
