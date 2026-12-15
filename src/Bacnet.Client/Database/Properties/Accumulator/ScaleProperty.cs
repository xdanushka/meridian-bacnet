using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class ScaleProperty : BacnetPropertyBase
{
    private BacnetScale _value;

    public ScaleProperty(BacnetObjectBase parent, BacnetScale defaultValue)
        : base(BacnetPropertyIdentifier.Scale, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetScale";

    public BacnetScale Scale
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetScale scale)
            _value = scale;
    }
}
