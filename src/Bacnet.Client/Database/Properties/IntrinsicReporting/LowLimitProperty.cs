using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// The lower threshold below which Present_Value triggers an event transition
/// to LowLimit state (if LimitEnable bit 0 is set).
/// ASHRAE 135-2020: Low_Limit (property 59)
/// </summary>
public class LowLimitProperty : BacnetPropertyBase
{
    private float _value;

    public LowLimitProperty(BacnetObjectBase parent, float defaultValue = float.MinValue)
        : base(BacnetPropertyIdentifier.LowLimit, parent)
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
