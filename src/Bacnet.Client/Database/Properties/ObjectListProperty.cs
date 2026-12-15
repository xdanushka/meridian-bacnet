using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ObjectListProperty : GenericBacnetProperty<BacnetObjectId[]>
{
    public ObjectListProperty(BacnetObjectBase parent, BacnetObjectId[] defaultValue = null)
        : base(BacnetPropertyIdentifier.ObjectList, parent, defaultValue ?? Array.Empty<BacnetObjectId>())
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    public override string PropertyType => "BacnetObjectId[]";
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectId[] array)
            _value = array;
        else
            _value = [];
    }
}
