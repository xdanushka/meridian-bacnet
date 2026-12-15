using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class PresentValueProperty : BacnetPropertyBase
{
    private float _value;

    public PresentValueProperty(BacnetObjectBase parent, float defaultValue = 0.0f)
        : base(BacnetPropertyIdentifier.PresentValue, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType =>
        (Parent.ObjectId.Type == BacnetObjectType.AnalogValue || Parent.ObjectId.Type == BacnetObjectType.AnalogOutput)
            ? BacnetPropertyAccess.Commandable
            : BacnetPropertyAccess.Writable;

    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Real;

    public override string WriteRejectedReason =>
        Parent.ObjectId.Type == BacnetObjectType.AnalogInput
            ? "PresentValue can only be written when Out_Of_Service is TRUE."
            : "Property is not writable in its current state.";

    public override bool CanWrite()
    {
        if (AccessType == BacnetPropertyAccess.ReadOnly) return false;

        if (Parent.ObjectId.Type == BacnetObjectType.AnalogInput)
        {
            var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
            return oos?.GetValue().RawValue is bool b && b;
        }

        return true;
    }

    public float Value
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() => BacnetValue.FromReal(_value);
    public override void SetValue(BacnetValue value)
    {
        _value = value.RawValue is float f ? f : Convert.ToSingle(value.RawValue);
    }
}
