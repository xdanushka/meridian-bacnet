using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class OutOfServiceProperty : GenericBacnetProperty<bool>
{
    public OutOfServiceProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.OutOfService, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue() => new(BacnetApplicationTags.Boolean, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is bool b)
            _value = b;
        else
            _value = Convert.ToBoolean(value.RawValue);
    }
}
