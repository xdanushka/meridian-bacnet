using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Backup;

public class BackupFailureTimeoutProperty : GenericBacnetProperty<uint>
{
    public BackupFailureTimeoutProperty(BacnetObjectBase parent, uint defaultValue = 300) // Default to 300 seconds
        : base(BacnetPropertyIdentifier.BackupFailureTimeout, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);
    public override void SetValue(BacnetValue value) => _value = Convert.ToUInt32(value.RawValue);
}
