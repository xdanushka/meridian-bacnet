using System;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Recipient_List property of a Notification Class Object.
/// </summary>
public class RecipientListProperty : GenericBacnetProperty<BacnetDestination[]>
{
    public RecipientListProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.RecipientList, parent, Array.Empty<BacnetDestination>())
    {
    }

    public RecipientListProperty(BacnetObjectBase parent, BacnetDestination[] defaultValue)
        : base(BacnetPropertyIdentifier.RecipientList, parent, defaultValue)
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override bool CanWrite()
    {
        if (Parent is NotificationClassObject notificationClass)
            return notificationClass.IsRecipientListWritable;

        return base.CanWrite();
    }

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    public override string PropertyType => "Array of BacnetDestination";

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDestination[] array)
            _value = array;
    }

    public override string ToString()
    {
        if (_value == null || _value.Length == 0) return "[]";
        return string.Join("; ", _value.Select(r => r.ToString()));
    }
}
