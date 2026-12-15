using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

public class LoggingObjectProperty : GenericBacnetProperty<BacnetObjectId>
{
    public static BacnetObjectId Uninitialized { get; } =
        new(BacnetObjectType.TrendLog, BacnetObjectId.MaxInstance);

    public LoggingObjectProperty(BacnetObjectBase parent, BacnetObjectId? defaultValue = null)
        : base(BacnetPropertyIdentifier.LoggingObject, parent, defaultValue ?? Uninitialized)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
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
