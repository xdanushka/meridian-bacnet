using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class TriggerProperty : GenericBacnetProperty<bool>
{
    public TriggerProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.Trigger, parent, false)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue() => BacnetValue.FromBoolean(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToBoolean(value.RawValue);
    }
}
