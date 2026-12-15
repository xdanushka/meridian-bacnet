using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ModelNameProperty : GenericBacnetProperty<string>
{
    public ModelNameProperty(BacnetObjectBase parent, string defaultValue = "")
        : base(BacnetPropertyIdentifier.ModelName, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;

    public override BacnetValue GetValue() => BacnetValue.FromString(_value);
    public override void SetValue(BacnetValue value) => _value = value.RawValue?.ToString() ?? "";
}
