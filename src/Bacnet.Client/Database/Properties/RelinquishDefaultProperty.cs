using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class RelinquishDefaultProperty : GenericBacnetProperty<float>
{
    public RelinquishDefaultProperty(BacnetObjectBase parent, float defaultValue = 0.0f)
        : base(BacnetPropertyIdentifier.RelinquishDefault, parent, defaultValue)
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
