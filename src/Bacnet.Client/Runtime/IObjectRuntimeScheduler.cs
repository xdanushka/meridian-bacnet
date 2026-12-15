using Bacnet.Core;
using Bacnet.Client.Database;

namespace Bacnet.Client.Runtime;

public interface IObjectRuntimeScheduler
{
    void Register(IPeriodicRuntimeParticipant participant);
    void Unregister(BacnetObjectId objectId);
    void RegisterTickable(ITickable tickable, BacnetObjectId objectId);
    void UnregisterTickable(BacnetObjectId objectId);
    void RegisterSecondaryTick(Action tick);
    void UnregisterSecondaryTick(Action tick);
    void Start();
    Task StopAsync();
}
