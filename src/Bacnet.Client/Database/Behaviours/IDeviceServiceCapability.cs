using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database.Behaviours;

public interface IDeviceServiceCapability : IDisposable
{
    BacnetServicesSupported AdvertisedServices { get; }
    void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty);
    void Unregister();
}
