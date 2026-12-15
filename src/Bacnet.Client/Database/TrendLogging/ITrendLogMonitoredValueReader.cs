using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Reads the monitored property referenced by a Trend Log object.
/// </summary>
public interface ITrendLogMonitoredValueReader
{
    TrendLogAcquisitionResult Read(BacnetDeviceObjectPropertyReference reference);
}
