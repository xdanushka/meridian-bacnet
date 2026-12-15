using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Ack_Required property of a Notification Class Object.
/// Mapped as a BitString of 3 bits (To-OffNormal, To-Fault, To-Normal).
/// </summary>
public class AckRequiredProperty : GenericBacnetProperty<BacnetBitString>, IBitStringProperty
{
    public AckRequiredProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.AckRequired, parent, BacnetBitString.FromBits(new bool[] { true, true, true }))
    {
    }

    public AckRequiredProperty(BacnetObjectBase parent, BacnetBitString defaultValue)
        : base(BacnetPropertyIdentifier.AckRequired, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.BitString, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBitString bs)
            _value = bs;
    }

    public string[] GetBitNames() => new[] { "To-OffNormal", "To-Fault", "To-Normal" };

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
