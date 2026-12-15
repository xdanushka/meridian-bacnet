using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the COV_Increment property of analog objects.
/// Used to determine the minimum change in Present_Value that triggers a COV notification.
/// ASHRAE 135-2020: COV_Increment (property 22)
/// </summary>
public class COVIncrementProperty : GenericBacnetProperty<float>
{
    public COVIncrementProperty(BacnetObjectBase parent, float defaultValue = 0.5f)
        : base(BacnetPropertyIdentifier.CovIncrement, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Real;

    public override BacnetValue GetValue() => BacnetValue.FromReal(_value);
    public override void SetValue(BacnetValue value)
    {
        _value = value.RawValue is float f ? f : Convert.ToSingle(value.RawValue);
    }
}
