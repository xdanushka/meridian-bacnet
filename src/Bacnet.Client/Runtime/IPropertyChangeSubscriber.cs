using Bacnet.Core;

namespace Bacnet.Client.Runtime;

public interface IPropertyChangeSubscriber
{
    BacnetDeviceObjectPropertyReference MonitoredReference { get; }
    void OnPropertyChanged(BacnetValue value);
}
