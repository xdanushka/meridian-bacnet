using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

public class EventParametersProperty : BacnetPropertyBase
{
    private BacnetEventParameter _value;

    public EventParametersProperty(BacnetObjectBase parent, BacnetEventParameter defaultValue)
        : base(BacnetPropertyIdentifier.EventParameters, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetEventParameter";

    public BacnetEventParameter Value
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
        if (value.RawValue is BacnetEventParameter parameter)
        {
            _value = parameter;
        }
    }
}
