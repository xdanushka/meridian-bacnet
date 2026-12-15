using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the APDU_Segment_Timeout property of the Device Object.
/// </summary>
public class ApduSegmentTimeoutProperty : GenericBacnetProperty<uint>
{
    public ApduSegmentTimeoutProperty(BacnetObjectBase parent, uint defaultValue = 5000)
        : base(BacnetPropertyIdentifier.ApduSegmentTimeout, parent, defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue() => BacnetValue.FromUnsigned(_value);

    public override void SetValue(BacnetValue value)
    {
        _value = Convert.ToUInt32(value.RawValue);
    }
}
