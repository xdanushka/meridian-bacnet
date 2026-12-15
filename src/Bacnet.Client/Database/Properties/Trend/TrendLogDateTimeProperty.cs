using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class TrendLogDateTimeProperty : GenericBacnetProperty<BacnetDateTime>
{
    private static BacnetDateTime UnspecifiedDateTime => new(
        new BacnetDate(BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified),
        new BacnetTime(255, 255, 255, 255));

    public TrendLogDateTimeProperty(BacnetPropertyIdentifier propertyId, BacnetObjectBase parent)
        : base(propertyId, parent, UnspecifiedDateTime)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.DateTime;

    public override BacnetValue GetValue()
    {
        if (_value.IsUnspecified)
            return new BacnetValue(BacnetApplicationTags.DateTime, _value);

        return BacnetValue.FromDateTime(_value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDateTime dt)
            _value = dt;
        else if (value.Tag == BacnetApplicationTags.Null)
            _value = default;
    }
}
