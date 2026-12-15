using Bacnet.Core;

namespace Bacnet.Client.Database;

public interface IBacnetObjectFactory
{
    BacnetObjectBase CreateObject(BacnetObjectId objectId, BacnetObjectDatabase database);
}
