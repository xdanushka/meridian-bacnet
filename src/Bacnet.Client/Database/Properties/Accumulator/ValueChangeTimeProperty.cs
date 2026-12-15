using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class ValueChangeTimeProperty : GenericBacnetProperty<BacnetDateTime>
{
    public ValueChangeTimeProperty(BacnetObjectBase parent, BacnetDateTime defaultValue)
        : base(BacnetPropertyIdentifier.ValueChangeTime, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.DateTime;

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.DateTime, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDateTime dt)
            _value = dt;
    }
}
