using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class ValueSetProperty : GenericBacnetProperty<uint>
{
    public ValueSetProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.ValueSet, parent, defaultValue)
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
