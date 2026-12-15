using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class EventStateProperty : GenericBacnetProperty<BacnetEventState>
{
    public EventStateProperty(BacnetObjectBase parent, BacnetEventState defaultValue = BacnetEventState.Normal)
        : base(BacnetPropertyIdentifier.EventState, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u)
            _value = (BacnetEventState)u;
        else if (value.RawValue is BacnetEventState e)
            _value = e;
        else
            _value = (BacnetEventState)Convert.ToUInt32(value.RawValue);
    }
}
