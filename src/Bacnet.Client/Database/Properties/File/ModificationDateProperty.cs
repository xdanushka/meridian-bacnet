using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.File;

public class ModificationDateProperty : GenericBacnetProperty<BacnetDateTime>
{
    public ModificationDateProperty(BacnetObjectBase parent, BacnetDateTime defaultValue = default)
        : base(BacnetPropertyIdentifier.ModificationDate, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.DateTime;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.DateTime, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDateTime dt)
            _value = dt;
    }
}
