using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class ValueBeforeChangeProperty : GenericBacnetProperty<uint>
{
    public ValueBeforeChangeProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.ValueBeforeChange, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = AccumulatorCount.ToUnsigned(value);
    }
}
