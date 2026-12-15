using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class StatusFlagsProperty : GenericBacnetProperty<BacnetBitString>, IBitStringProperty
{
    public StatusFlagsProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.StatusFlags, parent, BacnetBitString.FromBits(new[] { false, false, false, false }))
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public void SetInAlarmBit(bool value)     => UpdateBit(0, value);
    public void SetFaultBit(bool value)       => UpdateBit(1, value);
    public void SetOverriddenBit(bool value)  => UpdateBit(2, value);
    public void SetOutOfServiceBit(bool value) => UpdateBit(3, value);

    public bool InAlarm     => _value[0];
    public bool Fault       => _value[1];
    public bool Overridden  => _value[2];
    public bool OutOfService => _value[3];

    private void UpdateBit(int index, bool set)
    {
        _value = set ? _value.WithBitSet(index) : _value.WithBitCleared(index);
    }

    public override BacnetValue GetValue() => BacnetValue.FromBitString(_value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBitString bs)
        {
            _value = bs;
        }
        else
        {
            _value = BacnetBitString.FromBits(new[] { false, false, false, false });
        }
    }

    public string[] GetBitNames() => new[] { "In Alarm", "Fault", "Overridden", "Out Of Service" };

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
