using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class LogIntervalProperty : BacnetPropertyBase
{
    private uint _value;

    public LogIntervalProperty(BacnetObjectBase parent, uint defaultValue = 1000)
        : base(BacnetPropertyIdentifier.LogInterval, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public uint Value
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToUInt32(value.RawValue);
    }
}
