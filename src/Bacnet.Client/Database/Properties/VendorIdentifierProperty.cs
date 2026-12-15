using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class VendorIdentifierProperty : GenericBacnetProperty<uint>
{
    public VendorIdentifierProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.VendorIdentifier, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToUInt32(value.RawValue);
}
