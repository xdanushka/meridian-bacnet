using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Master enable/disable switch for intrinsic reporting on this object.
/// When FALSE, no event transitions are generated even if limits are exceeded.
/// ASHRAE 135-2020: Event_Detection_Enable (property 353)
/// </summary>
public class EventDetectionEnableProperty : BacnetPropertyBase
{
    private bool _value;

    public EventDetectionEnableProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.EventDetectionEnable, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public bool Value { get => _value; set => _value = value; }

    public override BacnetValue GetValue() => new(BacnetApplicationTags.Boolean, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is bool b) _value = b;
        else _value = Convert.ToBoolean(value.RawValue);
    }
}
