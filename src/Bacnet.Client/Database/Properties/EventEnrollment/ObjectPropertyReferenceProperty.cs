using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

public class ObjectPropertyReferenceProperty : BacnetPropertyBase
{
    private BacnetDeviceObjectPropertyReference _value;

    public ObjectPropertyReferenceProperty(BacnetObjectBase parent, BacnetDeviceObjectPropertyReference defaultValue)
        : base(BacnetPropertyIdentifier.ObjectPropertyReference, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetDeviceObjectPropertyReference";

    public BacnetDeviceObjectPropertyReference Value
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue()
    {
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDeviceObjectPropertyReference reference)
        {
            _value = reference;
        }
    }
}
