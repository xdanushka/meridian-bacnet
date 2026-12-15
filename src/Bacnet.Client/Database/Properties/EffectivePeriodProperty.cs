using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Effective_Period property of the Schedule Object.
/// </summary>
public class EffectivePeriodProperty : GenericBacnetProperty<BacnetDateRange>
{
    public EffectivePeriodProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EffectivePeriod, parent, new BacnetDateRange(
            new BacnetDate(255, 255, 255, 255),
            new BacnetDate(255, 255, 255, 255)
        ))
    {
    }

    public EffectivePeriodProperty(BacnetObjectBase parent, BacnetDateRange defaultValue)
        : base(BacnetPropertyIdentifier.EffectivePeriod, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "DateRange";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDateRange dr)
            _value = dr;
    }

    public override string ToString()
    {
        return $"Start={_value.StartDate}, End={_value.EndDate}";
    }
}
