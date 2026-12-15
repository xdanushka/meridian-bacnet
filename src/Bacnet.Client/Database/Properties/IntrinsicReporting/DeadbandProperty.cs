using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// The hysteresis band that Present_Value must recover by before a return-to-Normal
/// transition is allowed from HighLimit or LowLimit state.
/// - For HighLimit: recovery requires PV &lt;= HighLimit - Deadband
/// - For LowLimit:  recovery requires PV &gt;= LowLimit + Deadband
/// ASHRAE 135-2020: Deadband (property 25)
/// </summary>
public class DeadbandProperty : BacnetPropertyBase
{
    private float _value;

    public DeadbandProperty(BacnetObjectBase parent, float defaultValue = 0.0f)
        : base(BacnetPropertyIdentifier.Deadband, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Real;

    public float Value { get => _value; set => _value = value; }

    public override BacnetValue GetValue() => BacnetValue.FromReal(_value);
    public override void SetValue(BacnetValue value)
    {
        _value = value.RawValue is float f ? f : Convert.ToSingle(value.RawValue);
    }
}
