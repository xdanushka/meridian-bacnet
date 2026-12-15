using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Two-bit control enabling each individual limit independently:
///   Bit 0 (LowLimitEnable):  enables the low limit alarm detection
///   Bit 1 (HighLimitEnable): enables the high limit alarm detection
/// ASHRAE 135-2020: Limit_Enable (property 52)
/// </summary>
public class LimitEnableProperty : BacnetPropertyBase, IBitStringProperty
{
    private BacnetBitString _value;

    public LimitEnableProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.LimitEnable, parent)
    {
        // Default: both limits disabled
        _value = BacnetBitString.FromBits(new[] { false, false });
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public bool LowLimitEnabled  => _value[0];
    public bool HighLimitEnabled => _value[1];

    public override BacnetValue GetValue() => new(BacnetApplicationTags.BitString, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetBitString bs) _value = bs;
    }

    public string[] GetBitNames() => new[] { "LowLimit", "HighLimit" };

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
