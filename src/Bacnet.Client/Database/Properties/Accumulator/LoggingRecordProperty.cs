using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class LoggingRecordProperty : BacnetPropertyBase
{
    private BacnetAccumulatorRecord _value = BacnetAccumulatorRecord.StartingUninitialized;

    public LoggingRecordProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.LoggingRecord, parent)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetAccumulatorRecord";

    public BacnetAccumulatorRecord Record
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetAccumulatorRecord record)
            _value = record;
    }
}
