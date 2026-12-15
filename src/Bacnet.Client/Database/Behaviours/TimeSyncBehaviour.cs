using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database.Behaviours;

public class TimeSyncBehaviour : IDeviceServiceCapability
{
    private DeviceObject? _owner;
    private ProtocolServicesSupportedProperty? _servicesProperty;

    private LocalTimeProperty? _localTime;
    private LocalDateProperty? _localDate;
    private UtcOffsetProperty? _utcOffset;
    private DaylightSavingsStatusProperty? _daylightSavingsStatus;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.TimeSynchronization | BacnetServicesSupported.UtcTimeSynchronization;

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _owner = owner;
        _servicesProperty = servicesProperty;

        _localTime = new LocalTimeProperty(owner);
        _localDate = new LocalDateProperty(owner);
        _utcOffset = new UtcOffsetProperty(owner);
        _daylightSavingsStatus = new DaylightSavingsStatusProperty(owner);

        owner.AddPropertyInternal(_localTime);
        owner.AddPropertyInternal(_localDate);
        owner.AddPropertyInternal(_utcOffset);
        owner.AddPropertyInternal(_daylightSavingsStatus);

        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        if (_owner != null)
        {
            if (_localTime != null) _owner.RemovePropertyInternal(_localTime.PropertyId);
            if (_localDate != null) _owner.RemovePropertyInternal(_localDate.PropertyId);
            if (_utcOffset != null) _owner.RemovePropertyInternal(_utcOffset.PropertyId);
            if (_daylightSavingsStatus != null) _owner.RemovePropertyInternal(_daylightSavingsStatus.PropertyId);
        }

        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void Dispose()
    {
        Unregister();
    }
}
