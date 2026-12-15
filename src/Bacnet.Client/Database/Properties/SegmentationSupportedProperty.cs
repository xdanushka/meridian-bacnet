using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class SegmentationSupportedProperty : BacnetPropertyBase
{
    private BacnetSegmentation _value;

    public SegmentationSupportedProperty(BacnetObjectBase parent, BacnetSegmentation defaultValue = BacnetSegmentation.SegmentedBoth)
        : base(BacnetPropertyIdentifier.SegmentationSupported, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        _value = (BacnetSegmentation)Convert.ToUInt32(value.RawValue);
    }

    public override string ToString()
    {
        return _value.ToString();
    }
}
