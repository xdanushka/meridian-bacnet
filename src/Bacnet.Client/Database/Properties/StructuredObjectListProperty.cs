using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class StructuredObjectListProperty : BacnetPropertyBase
{
    private readonly DeviceObject _deviceParent;

    public StructuredObjectListProperty(DeviceObject parent)
        : base(BacnetPropertyIdentifier.StructuredObjectList, parent)
    {
        _deviceParent = parent;
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override BacnetValue GetValue()
    {
        var database = _deviceParent.DatabaseRef;
        var structuredObjectIds = database.GetAllObjects()
            .Where(o => o.ObjectId.Type == BacnetObjectType.StructuredView)
            .Select(o => o.ObjectId)
            .ToArray();

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, structuredObjectIds);
    }

    public override void SetValue(BacnetValue value)
    {
        throw new InvalidOperationException("Structured_Object_List is read-only.");
    }
}
