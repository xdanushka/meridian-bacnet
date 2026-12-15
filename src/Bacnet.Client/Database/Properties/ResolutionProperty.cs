using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ResolutionProperty : GenericBacnetProperty<float>
{
    public ResolutionProperty(BacnetObjectBase parent, float defaultValue = 0.1f)
        : base(BacnetPropertyIdentifier.Resolution, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Real;

    public override BacnetValue GetValue() => BacnetValue.FromReal(_value);
    public override void SetValue(BacnetValue value)
    {
        _value = value.RawValue is float f ? f : Convert.ToSingle(value.RawValue);
    }
}
