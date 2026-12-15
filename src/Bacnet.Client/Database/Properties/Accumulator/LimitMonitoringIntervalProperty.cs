using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class LimitMonitoringIntervalProperty : GenericBacnetProperty<uint>
{
    public const uint DefaultSeconds = 60;

    public LimitMonitoringIntervalProperty(BacnetObjectBase parent, uint defaultValue = DefaultSeconds)
        : base(BacnetPropertyIdentifier.LimitMonitoringInterval, parent, defaultValue)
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
