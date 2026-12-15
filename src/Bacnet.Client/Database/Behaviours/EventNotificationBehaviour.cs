using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises event notification services supported by the device.
/// </summary>
public class EventNotificationBehaviour : IDeviceServiceCapability
{
    private ProtocolServicesSupportedProperty? _servicesProperty;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.UnconfirmedEventNotification |
        BacnetServicesSupported.ConfirmedEventNotification;

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _servicesProperty = servicesProperty;
        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void Dispose()
    {
        Unregister();
    }
}
