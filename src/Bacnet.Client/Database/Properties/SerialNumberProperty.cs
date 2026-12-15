using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class SerialNumberProperty : GenericBacnetProperty<string>
{
    public SerialNumberProperty(BacnetObjectBase parent, string defaultValue = "")
        : base(BacnetPropertyIdentifier.SerialNumber, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;

    public override BacnetValue GetValue() => BacnetValue.FromString(_value);
    public override void SetValue(BacnetValue value) => _value = value.RawValue?.ToString() ?? "";
}
