using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

/// <summary>
/// Read-only Event_Type derived from Event_Parameters per ASHRAE 135-2020 §12.12.
/// </summary>
public class EventTypeProperty : BacnetPropertyBase
{
    private BacnetEventType _value;

    public EventTypeProperty(BacnetObjectBase parent, BacnetEventType initialValue)
        : base(BacnetPropertyIdentifier.EventType, parent)
    {
        _value = initialValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public BacnetEventType Value
    {
        get => _value;
        set => _value = value;
    }

    public override bool CanWrite() => false;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint u)
            _value = (BacnetEventType)u;
    }
}
