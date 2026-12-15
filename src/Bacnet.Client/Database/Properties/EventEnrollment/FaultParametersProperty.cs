using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

public class FaultParametersProperty : BacnetPropertyBase
{
    private BacnetFaultParameter _value;

    public FaultParametersProperty(BacnetObjectBase parent, BacnetFaultParameter defaultValue)
        : base(BacnetPropertyIdentifier.FaultParameters, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetFaultParameter";

    public BacnetFaultParameter Value
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetFaultParameter parameter)
            _value = parameter;
    }
}
