using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Priority property of the Notification Class Object.
/// Contains an array of 3 unsigned integers: To-OffNormal, To-Fault, To-Normal.
/// </summary>
public class NCPriorityProperty : GenericBacnetProperty<uint[]>
{
    public NCPriorityProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.Priority, parent, new uint[] { 64, 64, 64 })
    {
    }

    public NCPriorityProperty(BacnetObjectBase parent, uint[] defaultValue)
        : base(BacnetPropertyIdentifier.Priority, parent, defaultValue)
    {
        if (defaultValue == null || defaultValue.Length != 3)
            throw new ArgumentException("Priority array must contain exactly 3 elements.");
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of Unsigned";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is uint[] array && array.Length == 3)
        {
            NotificationClass.NotificationClassPriorityValidator.ValidateArray(array);
            _value = array;
        }
        else if (value.RawValue is object[] objArray && objArray.Length == 3)
        {
            var converted = objArray.Select(Convert.ToUInt32).ToArray();
            NotificationClass.NotificationClassPriorityValidator.ValidateArray(converted);
            _value = converted;
        }
    }

    public override string ToString()
    {
        if (_value == null) return "[]";
        return $"[To-OffNormal={_value[0]}, To-Fault={_value[1]}, To-Normal={_value[2]}]";
    }
}
