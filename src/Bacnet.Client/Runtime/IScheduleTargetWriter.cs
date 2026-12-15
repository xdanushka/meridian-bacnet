using Bacnet.Core;

namespace Bacnet.Client.Runtime;

/// <summary>
/// Writes a Schedule object's Present_Value to all List_Of_Object_Property_References targets.
/// </summary>
public interface IScheduleTargetWriter
{
    void WriteToTargets(
        BacnetDeviceObjectPropertyReference[] targets,
        BacnetValue value,
        uint priority);
}
