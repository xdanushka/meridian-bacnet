using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ActiveTextProperty : GenericBacnetProperty<string>
{
    public ActiveTextProperty(BacnetObjectBase parent, string defaultValue = "Active")
        : base(BacnetPropertyIdentifier.ActiveText, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;

    public override BacnetValue GetValue() => BacnetValue.FromString(_value);
    public override void SetValue(BacnetValue value) => _value = value.RawValue?.ToString() ?? "";
}
