using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class IntervalOffsetProperty : GenericBacnetProperty<uint>
{
    public IntervalOffsetProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.IntervalOffset, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value) =>
        _value = Convert.ToUInt32(value.RawValue);
}
