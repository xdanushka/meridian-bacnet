using Bacnet.Core;

namespace Bacnet.Client.Database;

/// <summary>
/// Optional hook for host-specific CreateObject/DeleteObject policy (resource caps, simulation cleanup).
/// </summary>
public interface IObjectLifecycleObserver
{
    BacnetError? ValidateCreate(BacnetObjectType objectType, int existingCountForType, int totalObjectsExcludingDevice);

    void OnCreated(BacnetObjectId objectId);

    void OnDeleted(BacnetObjectId objectId);
}
