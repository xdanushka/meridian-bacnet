using Bacnet.Client.Database.Properties;
using Bacnet.Core;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises BACnet alarm management services on the device.
/// </summary>
public class AlarmManagementBehaviour : IDeviceServiceCapability
{
    private ProtocolServicesSupportedProperty? _servicesProperty;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.AcknowledgeAlarm |
        BacnetServicesSupported.GetAlarmSummary |
        BacnetServicesSupported.GetEnrollmentSummary |
        BacnetServicesSupported.GetEventInformation;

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
