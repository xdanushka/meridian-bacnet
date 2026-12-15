using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class UnitsProperty : GenericBacnetProperty<BacnetEngineeringUnits>
{
    public UnitsProperty(BacnetObjectBase parent, BacnetEngineeringUnits defaultValue = BacnetEngineeringUnits.NoUnits)
        : base(BacnetPropertyIdentifier.Units, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u)
            _value = (BacnetEngineeringUnits)u;
        else if (value.RawValue is BacnetEngineeringUnits eu)
            _value = eu;
        else
            _value = (BacnetEngineeringUnits)Convert.ToUInt32(value.RawValue);
    }



    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
