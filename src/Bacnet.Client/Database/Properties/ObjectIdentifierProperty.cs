using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ObjectIdentifierProperty : GenericBacnetProperty<BacnetObjectId>
{
    public ObjectIdentifierProperty(BacnetObjectBase parent, BacnetObjectId value)
        : base(BacnetPropertyIdentifier.ObjectIdentifier, parent, value)
    {
    }

    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ObjectId;

    public override BacnetValue GetValue() => BacnetValue.FromObjectId(_value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectId oid)
            _value = oid;
        else
            throw new ArgumentException("Value must be a BacnetObjectId.", nameof(value));
    }
}
