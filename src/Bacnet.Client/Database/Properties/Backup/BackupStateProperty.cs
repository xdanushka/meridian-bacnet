using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Backup;

public class BackupStateProperty : GenericBacnetProperty<BacnetBackupState>
{
    public BackupStateProperty(BacnetObjectBase parent, BacnetBackupState defaultValue = BacnetBackupState.Idle)
        : base(BacnetPropertyIdentifier.BackupAndRestoreState, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value) => _value = (BacnetBackupState)Convert.ToUInt32(value.RawValue);
}
