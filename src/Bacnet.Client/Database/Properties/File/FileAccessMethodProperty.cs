using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class FileAccessMethodProperty : GenericBacnetProperty<BacnetFileAccessMethod>
{
    public FileAccessMethodProperty(BacnetObjectBase parent, BacnetFileAccessMethod defaultValue = BacnetFileAccessMethod.StreamAccess)
        : base(BacnetPropertyIdentifier.FileAccessMethod, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value) => _value = (BacnetFileAccessMethod)Convert.ToUInt32(value.RawValue);
}
