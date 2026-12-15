using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Debug;

public readonly struct PropertyAccessContext
{
    public PropertyAccessContext(
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? propertyArrayIndex,
        BacnetConfirmedServiceChoice service,
        BacnetAddress source)
    {
        ObjectId = objectId;
        PropertyId = propertyId;
        PropertyArrayIndex = propertyArrayIndex;
        Service = service;
        Source = source;
    }

    public BacnetObjectId ObjectId { get; }
    public BacnetPropertyIdentifier PropertyId { get; }
    public uint? PropertyArrayIndex { get; }
    public BacnetConfirmedServiceChoice Service { get; }
    public BacnetAddress Source { get; }
}
