using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// When TRUE, suppresses algorithm evaluation without disabling the event reporting
/// infrastructure. Allows external inhibit control without changing Event_Detection_Enable.
/// ASHRAE 135-2020: Event_Algorithm_Inhibit (property 354)
/// </summary>
public class EventAlgorithmInhibitProperty : BacnetPropertyBase
{
    private bool _value;

    public EventAlgorithmInhibitProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.EventAlgorithmInhibit, parent)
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
