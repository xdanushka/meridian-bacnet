using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class PropertyListProperty : BacnetPropertyBase
{
    public PropertyListProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.PropertyList, parent)
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override string PropertyType => "BacnetPropertyIdentifier[]";

    public override BacnetValue GetValue()
    {
        // Dynamically compute the list of properties, excluding certain system properties
        var keys = Parent.GetPropertyIdentifiers()
            .Where(k => k != BacnetPropertyIdentifier.ObjectName &&
                        k != BacnetPropertyIdentifier.ObjectType &&
                        k != BacnetPropertyIdentifier.ObjectIdentifier &&
                        k != BacnetPropertyIdentifier.PropertyList)
            .ToArray();
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, keys);
    }

    public override void SetValue(BacnetValue value)
    {
        // Property list is read-only; setting is a no-op
    }


}
