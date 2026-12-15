using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class ReadOnlyProperty : GenericBacnetProperty<bool>
{
    public ReadOnlyProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.ReadOnly, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue() => BacnetValue.FromBoolean(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToBoolean(value.RawValue);
}
