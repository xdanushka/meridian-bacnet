using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class ArchiveProperty : GenericBacnetProperty<bool>
{
    public ArchiveProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.Archive, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue() => BacnetValue.FromBoolean(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToBoolean(value.RawValue);
}
