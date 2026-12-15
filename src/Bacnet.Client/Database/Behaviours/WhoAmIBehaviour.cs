using System;
using System.Collections.Generic;
using Bacnet.Client.Database.Properties;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises Who-Am-I and You-Are and records the last received payloads.
/// </summary>
public class WhoAmIBehaviour : IDeviceServiceCapability
{
    private ProtocolServicesSupportedProperty? _servicesProperty;
    private readonly Dictionary<(ushort VendorId, string ModelName, string SerialNumber), uint> _assignedInstances = new();
    private uint _nextAssignedInstance;
    private bool _assignmentStarted;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.WhoAmI |
        BacnetServicesSupported.YouAre;

    public BacnetUnconfirmedServiceRequest.WhoAmI? LastWhoAmI { get; private set; }
    public BacnetUnconfirmedServiceRequest.YouAre? LastYouAre { get; private set; }
    public BacnetObjectId? AppliedDeviceIdentifier { get; private set; }
    public ReadOnlyMemory<byte>? AppliedMac { get; private set; }
    public uint? LastAssignedInstance { get; private set; }

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _servicesProperty = servicesProperty;
        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void RecordWhoAmI(BacnetUnconfirmedServiceRequest.WhoAmI request)
    {
        LastWhoAmI = request;
    }

    public void RecordYouAre(BacnetUnconfirmedServiceRequest.YouAre request)
    {
        LastYouAre = request;
    }

    public uint AssignOrLookup(BacnetUnconfirmedServiceRequest.WhoAmI request, uint thisDeviceInstance)
    {
        var key = (request.VendorId, request.ModelName, request.SerialNumber);
        if (_assignedInstances.TryGetValue(key, out var existing))
        {
            LastAssignedInstance = existing;
            return existing;
        }

        if (!_assignmentStarted)
        {
            _nextAssignedInstance = NextInstance(thisDeviceInstance);
            _assignmentStarted = true;
        }

        if (_nextAssignedInstance == thisDeviceInstance)
            _nextAssignedInstance = NextInstance(_nextAssignedInstance);

        var assigned = _nextAssignedInstance;
        _assignedInstances[key] = assigned;
        LastAssignedInstance = assigned;
        _nextAssignedInstance = NextInstance(assigned);
        return assigned;
    }

    public bool TryApplyYouAre(DeviceObject device, BacnetUnconfirmedServiceRequest.YouAre request)
    {
        if (!IdentityMatches(device, request))
            return false;

        if (request.DeviceIdentifier is { } assigned && assigned.Type == BacnetObjectType.Device)
            AppliedDeviceIdentifier = assigned;

        if (request.DeviceMacAddress is { Length: > 0 } mac)
            AppliedMac = mac;

        return AppliedDeviceIdentifier.HasValue || AppliedMac.HasValue;
    }

    public static bool IdentityMatches(DeviceObject device, BacnetUnconfirmedServiceRequest.YouAre request)
    {
        var vendorRaw = device.GetPropertyValue(BacnetPropertyIdentifier.VendorIdentifier)?.RawValue;
        uint vendor = vendorRaw is uint u ? u : Convert.ToUInt32(vendorRaw ?? 0);
        var model = device.GetPropertyValue(BacnetPropertyIdentifier.ModelName)?.RawValue?.ToString() ?? "";
        var serial = device.GetPropertyValue(BacnetPropertyIdentifier.SerialNumber)?.RawValue?.ToString() ?? "";
        return vendor == request.VendorId
            && string.Equals(model, request.ModelName, StringComparison.Ordinal)
            && string.Equals(serial, request.SerialNumber, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        Unregister();
    }

    private static uint NextInstance(uint instance)
    {
        var next = instance + 1;
        return next > BacnetObjectId.MaxInstance ? 0 : next;
    }
}
