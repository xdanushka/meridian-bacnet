using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ObjectTypeProperty : GenericBacnetProperty<BacnetObjectType>
{
    public ObjectTypeProperty(BacnetObjectBase parent, BacnetObjectType value)
        : base(BacnetPropertyIdentifier.ObjectType, parent, value)
    {
    }

    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Enumerated;

    public override BacnetValue GetValue() => BacnetValue.FromEnumerated((uint)_value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectType ot)
            _value = ot;
        else
            _value = (BacnetObjectType)Convert.ToUInt32(value.RawValue);
    }
}
