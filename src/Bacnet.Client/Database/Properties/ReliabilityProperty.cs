using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ReliabilityProperty : BacnetPropertyBase
{
    private uint _value;

    public ReliabilityProperty(BacnetObjectBase parent, BacnetReliability defaultValue = BacnetReliability.NoFaultDetected)
        : base(BacnetPropertyIdentifier.Reliability, parent)
    {
        _value = (uint)defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override string WriteRejectedReason => "Reliability can only be written when Out_Of_Service is TRUE.";

    public override bool CanWrite()
    {
        var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
        return oos?.GetValue().RawValue is bool b && b;
    }

    public BacnetReliability Reliability => (BacnetReliability)_value;
    public bool HasFault => Reliability != BacnetReliability.NoFaultDetected;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u)
            _value = u;
        else if (value.RawValue is BacnetReliability r)
            _value = (uint)r;
        else
            _value = Convert.ToUInt32(value.RawValue);
    }

    public override string ToString()
    {
        return ((BacnetReliability)_value).ToString();
    }
}
