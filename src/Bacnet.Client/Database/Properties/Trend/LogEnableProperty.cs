using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class LogEnableProperty : BacnetPropertyBase
{
    private bool _value;

    public LogEnableProperty(BacnetObjectBase parent, bool defaultValue = true)
        : base(BacnetPropertyIdentifier.Enable, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public bool Value
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() => BacnetValue.FromBoolean(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToBoolean(value.RawValue);
    }
}
