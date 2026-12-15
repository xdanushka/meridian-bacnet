using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database.Behaviours;

public class DeviceRestartBehaviour : IDeviceServiceCapability
{
    private DeviceObject? _owner;
    private ProtocolServicesSupportedProperty? _servicesProperty;

    private LastRestartReasonProperty? _lastRestartReason;
    private TimeOfDeviceRestartProperty? _timeOfDeviceRestart;

    public BacnetServicesSupported AdvertisedServices => BacnetServicesSupported.ReinitializeDevice;

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _owner = owner;
        _servicesProperty = servicesProperty;

        _lastRestartReason = new LastRestartReasonProperty(owner);
        _timeOfDeviceRestart = new TimeOfDeviceRestartProperty(owner);

        owner.AddPropertyInternal(_lastRestartReason);
        owner.AddPropertyInternal(_timeOfDeviceRestart);

        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        if (_owner != null)
        {
            if (_lastRestartReason != null) _owner.RemovePropertyInternal(_lastRestartReason.PropertyId);
            if (_timeOfDeviceRestart != null) _owner.RemovePropertyInternal(_timeOfDeviceRestart.PropertyId);
        }

        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void RecordRestart(BacnetRestartReason reason)
    {
        if (_lastRestartReason != null)
        {
            _lastRestartReason.Value = reason;
        }

        if (_timeOfDeviceRestart != null)
        {
            _timeOfDeviceRestart.Value = new BacnetTimeStamp(BacnetDateTime.FromDateTime(DateTime.Now));
        }
    }

    public void Dispose()
    {
        Unregister();
    }
}
