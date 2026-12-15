using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class StateTextProperty : GenericBacnetProperty<string[]>
{
    public StateTextProperty(BacnetObjectBase parent, uint numberOfStates = 1)
        : base(BacnetPropertyIdentifier.StateText, parent, new string[numberOfStates])
    {
        for (int i = 0; i < numberOfStates; i++)
        {
            _value[i] = $"State {i + 1}";
        }
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of CharacterString";

    public void Resize(uint newSize)
    {
        var old = _value;
        _value = new string[newSize];
        for (int i = 0; i < newSize; i++)
        {
            if (i < old.Length)
                _value[i] = old[i];
            else
                _value[i] = $"State {i + 1}";
        }
    }

    public override BacnetValue GetValue()
    {
        var values = _value.Select(s => BacnetValue.FromString(s)).ToArray();
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, values);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is string[] array)
        {
            _value = array;
        }
        else if (value.RawValue is BacnetValue[] bArray)
        {
            _value = bArray.Select(v => v.RawValue?.ToString() ?? "").ToArray();
        }

        var numStatesProp = Parent.GetProperty(BacnetPropertyIdentifier.NumberOfStates) as NumberOfStatesProperty;
        if (numStatesProp != null && numStatesProp.Value != (uint)_value.Length)
        {
            numStatesProp.Value = (uint)_value.Length;
            Parent.SetProperty(BacnetPropertyIdentifier.NumberOfStates, numStatesProp.GetValue());
        }
    }
}
