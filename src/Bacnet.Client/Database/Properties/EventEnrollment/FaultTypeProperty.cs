using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

/// <summary>
/// Read-only Fault_Type derived from Fault_Parameters per ASHRAE 135-2020 §12.12.
/// </summary>
public class FaultTypeProperty : BacnetPropertyBase
{
    private BacnetFaultType _value;

    public FaultTypeProperty(BacnetObjectBase parent, BacnetFaultType initialValue)
        : base(BacnetPropertyIdentifier.FaultType, parent)
    {
        _value = initialValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public BacnetFaultType Value
    {
        get => _value;
        set => _value = value;
    }

    public override bool CanWrite() => false;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u)
            _value = (BacnetFaultType)u;
    }
}
