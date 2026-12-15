using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ProtocolVersionProperty : GenericBacnetProperty<uint>
{
    public ProtocolVersionProperty(BacnetObjectBase parent, uint defaultValue = 1)
        : base(BacnetPropertyIdentifier.ProtocolVersion, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToUInt32(value.RawValue);
}
