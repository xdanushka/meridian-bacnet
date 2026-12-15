using Bacnet.Client.Database.Properties;
using Bacnet.Core;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises BACnet object-management services on the device.
/// </summary>
public class ObjectManagementBehaviour : IDeviceServiceCapability
{
    private ProtocolServicesSupportedProperty? _servicesProperty;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.CreateObject |
        BacnetServicesSupported.DeleteObject |
        BacnetServicesSupported.WritePropertyMultiple |
        BacnetServicesSupported.AddListElement |
        BacnetServicesSupported.RemoveListElement;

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
