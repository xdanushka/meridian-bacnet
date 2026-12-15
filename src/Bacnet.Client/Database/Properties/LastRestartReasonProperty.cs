using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Last_Restart_Reason property of the Device Object.
/// </summary>
public class LastRestartReasonProperty : GenericBacnetProperty<BacnetRestartReason>
{
    public LastRestartReasonProperty(BacnetObjectBase parent, BacnetRestartReason defaultValue = BacnetRestartReason.Unknown)
        : base(BacnetPropertyIdentifier.LastRestartReason, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetRestartReason reason)
            _value = reason;
        else
            _value = (BacnetRestartReason)Convert.ToUInt32(value.RawValue);
    }
}
