using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class UnsignedPresentValueProperty : GenericBacnetProperty<uint>
{
    public UnsignedPresentValueProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.PresentValue, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override string WriteRejectedReason =>
        "PresentValue can only be written when Out_Of_Service is TRUE.";

    public override bool CanWrite()
    {
        var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
        return oos?.GetValue().RawValue is bool b && b;
    }

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = AccumulatorCount.Wrap(AccumulatorCount.ToUnsigned(value), Parent);
    }
}
