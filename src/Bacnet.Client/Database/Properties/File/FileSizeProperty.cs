using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class FileSizeProperty : GenericBacnetProperty<uint>
{
    public FileSizeProperty(BacnetObjectBase parent, uint defaultValue = 0)
        : base(BacnetPropertyIdentifier.FileSize, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToUInt32(value.RawValue);
}
