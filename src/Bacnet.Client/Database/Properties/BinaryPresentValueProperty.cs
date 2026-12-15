using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class BinaryPresentValueProperty : GenericBacnetProperty<BacnetBinaryPV>
{
    public BinaryPresentValueProperty(BacnetObjectBase parent, BacnetBinaryPV defaultValue = BacnetBinaryPV.Inactive)
        : base(BacnetPropertyIdentifier.PresentValue, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType =>
        (Parent.ObjectId.Type == BacnetObjectType.BinaryOutput || Parent.ObjectId.Type == BacnetObjectType.BinaryValue)
            ? BacnetPropertyAccess.Commandable
            : BacnetPropertyAccess.Writable;

    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override string WriteRejectedReason =>
        Parent.ObjectId.Type == BacnetObjectType.BinaryInput
            ? "PresentValue can only be written when Out_Of_Service is TRUE."
            : "Property is not writable in its current state.";

    public override bool CanWrite()
    {
        if (Parent.ObjectId.Type == BacnetObjectType.BinaryInput)
        {
            var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
            return oos?.GetValue().RawValue is bool b && b;
        }
        return true;
    }

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBinaryPV pv)
            _value = pv;
        else
            _value = (BacnetBinaryPV)Convert.ToUInt16(value.RawValue);
    }
}
