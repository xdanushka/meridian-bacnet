using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Notification_Class property of a Notification Class Object.
/// Returns the unsigned integer corresponding to the object's instance number.
/// </summary>
public class NotificationClassProperty : BacnetPropertyBase
{
    public NotificationClassProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.NotificationClass, parent)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public override BacnetValue GetValue()
    {
        return BacnetValue.FromUnsigned(Parent.ObjectId.Instance);
    }

    public override void SetValue(BacnetValue value)
    {
        // Read-only
    }
}
