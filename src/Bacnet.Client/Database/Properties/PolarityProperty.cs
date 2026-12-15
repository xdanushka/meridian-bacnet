using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class PolarityProperty : GenericBacnetProperty<BacnetPolarity>
{
    public PolarityProperty(BacnetObjectBase parent, BacnetPolarity defaultValue = BacnetPolarity.Normal)
        : base(BacnetPropertyIdentifier.Polarity, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetPolarity p)
            _value = p;
        else
            _value = (BacnetPolarity)Convert.ToUInt16(value.RawValue);
    }
}
