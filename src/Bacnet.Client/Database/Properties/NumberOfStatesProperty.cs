using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class NumberOfStatesProperty : GenericBacnetProperty<uint>
{
    public NumberOfStatesProperty(BacnetObjectBase parent, uint defaultValue = 1)
        : base(BacnetPropertyIdentifier.NumberOfStates, parent, defaultValue)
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
            throw new ArgumentOutOfRangeException(nameof(value), "Number of states must be greater than zero.");
        }
        _value = val;
        
        // Also update StateText array size if StateText is present
        var stateTextProp = Parent.GetProperty(BacnetPropertyIdentifier.StateText) as StateTextProperty;
        if (stateTextProp != null)
        {
            stateTextProp.Resize(_value);
        }
    }
}
