using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class PrescaleProperty : BacnetPropertyBase
{
    private BacnetPrescale _value;

    public PrescaleProperty(BacnetObjectBase parent, BacnetPrescale? defaultValue = null)
        : base(BacnetPropertyIdentifier.Prescale, parent)
    {
        _value = defaultValue ?? BacnetPrescale.OneToOne;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetPrescale";

    public BacnetPrescale Prescale
    {
        get => _value;
        set => _value = value;
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetPrescale prescale)
            _value = prescale;
    }
}
