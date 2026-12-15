using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// The upper threshold above which Present_Value triggers an event transition
/// to HighLimit state (if LimitEnable bit 1 is set).
/// ASHRAE 135-2020: High_Limit (property 45)
/// </summary>
public class HighLimitProperty : BacnetPropertyBase
{
    private float _value;

    public HighLimitProperty(BacnetObjectBase parent, float defaultValue = float.MaxValue)
        : base(BacnetPropertyIdentifier.HighLimit, parent)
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
