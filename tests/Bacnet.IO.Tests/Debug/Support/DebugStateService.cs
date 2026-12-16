// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
using Bacnet.Client.Database;
using Bacnet.Core;

namespace Bacnet.Client.Debug;

public interface IDebugStateService
{
    void ApplyReliability(BacnetObjectId objectId, BacnetReliability reliability);

    void ApplyEventState(BacnetObjectId objectId, BacnetEventState state);

    void ResetToNormal(BacnetObjectId objectId);
}

public sealed class DebugStateService : IDebugStateService
{
    private readonly BacnetObjectDatabase _database;

    public DebugStateService(BacnetObjectDatabase database)
    {
        _database = database;
    }

    public void ApplyReliability(BacnetObjectId objectId, BacnetReliability reliability)
    {
        var obj = _database.GetObject(objectId);
        if (obj == null)
            throw new InvalidOperationException($"Object {objectId} not found.");

        obj.SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)reliability));
    }

    public void ApplyEventState(BacnetObjectId objectId, BacnetEventState state)
    {
        var obj = _database.GetObject(objectId);
        if (obj == null)
            throw new InvalidOperationException($"Object {objectId} not found.");

        if (obj.GetProperty(BacnetPropertyIdentifier.EventState) == null)
            throw new InvalidOperationException($"Object {objectId} does not support Event_State.");

        obj.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)state));
    }

    public void ResetToNormal(BacnetObjectId objectId)
    {
        var obj = _database.GetObject(objectId);
        if (obj == null)
            throw new InvalidOperationException($"Object {objectId} not found.");

        if (obj.GetProperty(BacnetPropertyIdentifier.Reliability) != null)
        {
            obj.SetProperty(
                BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
        }

        if (obj.GetProperty(BacnetPropertyIdentifier.EventState) != null)
        {
            obj.SetProperty(
                BacnetPropertyIdentifier.EventState,
                BacnetValue.FromEnumerated((uint)BacnetEventState.Normal));
        }
    }
}
