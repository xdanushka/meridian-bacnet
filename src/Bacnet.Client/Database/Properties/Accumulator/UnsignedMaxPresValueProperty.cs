using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class UnsignedMaxPresValueProperty : GenericBacnetProperty<uint>
{
    public UnsignedMaxPresValueProperty(BacnetObjectBase parent, uint defaultValue = AccumulatorCount.DefaultMaxPresValue)
        : base(BacnetPropertyIdentifier.MaxPresValue, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = AccumulatorCount.ToUnsigned(value);
    }
}
