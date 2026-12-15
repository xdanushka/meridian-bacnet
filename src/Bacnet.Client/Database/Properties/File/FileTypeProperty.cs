using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class FileTypeProperty : GenericBacnetProperty<string>
{
    public FileTypeProperty(BacnetObjectBase parent, string defaultValue = "Configuration")
        : base(BacnetPropertyIdentifier.FileType, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;

    public override BacnetValue GetValue() => BacnetValue.FromString(_value);
    public override void SetValue(BacnetValue value) => _value = value.RawValue?.ToString() ?? "";
}
