using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class MultiStatePresentValueProperty : GenericBacnetProperty<uint>
{
    public MultiStatePresentValueProperty(BacnetObjectBase parent, uint defaultValue = 1)
        : base(BacnetPropertyIdentifier.PresentValue, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType =>
        Parent.ObjectId.Type == BacnetObjectType.MultiStateInput
            ? BacnetPropertyAccess.Writable
            : BacnetPropertyAccess.Commandable;

    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override string WriteRejectedReason =>
        Parent.ObjectId.Type == BacnetObjectType.MultiStateInput
            ? "PresentValue can only be written when Out_Of_Service is TRUE."
            : "Property is not writable in its current state.";

    public override bool CanWrite()
    {
        if (Parent.ObjectId.Type == BacnetObjectType.MultiStateInput)
        {
            var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
            return oos?.GetValue().RawValue is bool b && b;
        }
        return true;
    }

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value)
    {
        uint val = Convert.ToUInt32(value.RawValue);
        
        // Present_Value shall always be greater than 0
        if (val == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "PresentValue must be greater than zero.");
        }

        // Optional check for upper bounds if Number_Of_States is present
        var oos = Parent.GetProperty(BacnetPropertyIdentifier.OutOfService);
        bool isOos = oos?.GetValue().RawValue is bool b && b;

        if (!isOos)
        {
            var numStatesProp = Parent.GetProperty(BacnetPropertyIdentifier.NumberOfStates);
            if (numStatesProp != null)
            {
                uint numStates = Convert.ToUInt32(numStatesProp.GetValue().RawValue);
                if (val > numStates)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), $"PresentValue must be between 1 and {numStates}.");
                }
            }
        }

        _value = val;
    }
}
