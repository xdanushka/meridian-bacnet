using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class MultiStateRelinquishDefaultProperty : GenericBacnetProperty<uint>
{
    public MultiStateRelinquishDefaultProperty(BacnetObjectBase parent, uint defaultValue = 1)
        : base(BacnetPropertyIdentifier.RelinquishDefault, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value)
    {
        uint val = Convert.ToUInt32(value.RawValue);
        if (val == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Relinquish_Default must be greater than zero.");
        }
        
        // Optional bounds check if NumberOfStates is present
        var numStatesProp = Parent.GetProperty(BacnetPropertyIdentifier.NumberOfStates);
        if (numStatesProp != null)
        {
            uint numStates = Convert.ToUInt32(numStatesProp.GetValue().RawValue);
            if (val > numStates)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"Relinquish_Default must be between 1 and {numStates}.");
            }
        }
        
        _value = val;
    }
}
