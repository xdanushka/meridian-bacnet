using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class InactiveTextProperty : GenericBacnetProperty<string>
{
    public InactiveTextProperty(BacnetObjectBase parent, string defaultValue = "Inactive")
        : base(BacnetPropertyIdentifier.InactiveText, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;

    public override BacnetValue GetValue() => BacnetValue.FromString(_value);
    public override void SetValue(BacnetValue value) => _value = value.RawValue?.ToString() ?? "";
}
