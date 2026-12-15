using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Priority_For_Writing property of the Schedule Object.
/// </summary>
public class PriorityForWritingProperty : GenericBacnetProperty<uint>
{
    public PriorityForWritingProperty(BacnetObjectBase parent, uint defaultValue = 16)
        : base(BacnetPropertyIdentifier.PriorityForWriting, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        uint val = Convert.ToUInt32(value.RawValue);
        if (val >= 1 && val <= 16)
            _value = val;
    }
}
