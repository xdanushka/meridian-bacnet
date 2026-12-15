using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.EventEnrollment;

public class EventTimeStampsProperty : BacnetPropertyBase
{
    private readonly BacnetDateTime[] _value = new BacnetDateTime[3];

    public EventTimeStampsProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EventTimeStamps, parent)
    {
        var unspecifiedDate = new BacnetDate(255, 255, 255, 255);
        var unspecifiedTime = new BacnetTime(255, 255, 255, 255);
        for (int i = 0; i < 3; i++)
        {
            _value[i] = new BacnetDateTime(unspecifiedDate, unspecifiedTime);
        }
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of BACnetTimeStamp";

    public BacnetDateTime[] Value => _value;

    public override BacnetValue GetValue()
    {
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDateTime[] timestamps && timestamps.Length == 3)
        {
            Array.Copy(timestamps, _value, 3);
        }
    }


}
