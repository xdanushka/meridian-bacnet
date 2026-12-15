using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.Cov;

namespace Bacnet.Client.Database;

public class DeviceObject : BacnetObjectBase
{
    private readonly BacnetObjectDatabase _databaseRef;
    public BacnetObjectDatabase DatabaseRef => _databaseRef;

    private DateTime? _syncBaseTime = null;
    private DateTime? _syncSystemTime = null;

    private readonly Dictionary<Type, IDeviceServiceCapability> _capabilities = new();

    public DeviceObject(BacnetObjectId objectId, BacnetObjectDatabase database, IEnumerable<IDeviceServiceCapability>? optionalCapabilities = null) : base(objectId)
    {
        _databaseRef = database;
        
        // Initialize standard required properties of Device Object
        AddProperty(new SystemStatusProperty(this, BacnetDeviceStatus.Operational));
        AddProperty(new VendorNameProperty(this, "Meridian Contributors"));
        AddProperty(new VendorIdentifierProperty(this, 999));
        AddProperty(new ModelNameProperty(this, "Meridian-Node-01"));
        AddProperty(new SerialNumberProperty(this, $"SN-{objectId.Instance}"));
        AddProperty(new FirmwareRevisionProperty(this, "1.0.0"));
        AddProperty(new ApplicationSoftwareVersionProperty(this, "1.0.0"));
        AddProperty(new ProtocolVersionProperty(this, 1));
        AddProperty(new ProtocolRevisionProperty(this, 22));

        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this, BacnetReliability.NoFaultDetected));

        // APDU settings
        AddProperty(new ApduTimeoutProperty(this, 6000));
        AddProperty(new NumberOfApduRetriesProperty(this, 3));
        AddProperty(new DatabaseRevisionProperty(this, 0));
        AddProperty(new ObjectListProperty(this));
        AddProperty(new DeployedProfileLocationProperty(this, ""));
        AddProperty(new LocationProperty(this, ""));
        AddProperty(new ProtocolObjectTypesSupportedProperty(this));
        
        var servicesProperty = new ProtocolServicesSupportedProperty(this);
        AddProperty(servicesProperty);
        
        AddProperty(new StructuredObjectListProperty(this));
        AddProperty(new MaxApduLengthAcceptedProperty(this));
        AddProperty(new SegmentationSupportedProperty(this));
        AddProperty(new MaxSegmentsAcceptedProperty(this));
        AddProperty(new ApduSegmentTimeoutProperty(this));
        AddProperty(new DeviceAddressBindingProperty(this));

        if (optionalCapabilities != null)
        {
            foreach (var cap in optionalCapabilities)
            {
                cap.Register(this, servicesProperty);
                _capabilities[cap.GetType()] = cap;
            }
        }
    }

    public T? GetCapability<T>() where T : class, IDeviceServiceCapability
    {
        return _capabilities.TryGetValue(typeof(T), out var cap) ? cap as T : null;
    }

    public void AddOrUpdateAddressBinding(BacnetObjectId deviceId, BacnetAddress address)
    {
        var prop = GetProperty(BacnetPropertyIdentifier.DeviceAddressBinding) as DeviceAddressBindingProperty;
        prop?.AddOrUpdate(deviceId, address);
    }

    public void SetAddressBindings(IEnumerable<BacnetAddressBinding> bindings)
    {
        var prop = GetProperty(BacnetPropertyIdentifier.DeviceAddressBinding) as DeviceAddressBindingProperty;
        prop?.SetBindings(bindings);
    }

    public void SynchronizeTime(DateTime newDateTime, bool isUtc)
    {
        _syncBaseTime = newDateTime;
        _syncSystemTime = DateTime.UtcNow;

        if (isUtc)
        {
            var utcOffsetProp = GetProperty(BacnetPropertyIdentifier.UtcOffset) as UtcOffsetProperty;
            var dstProp = GetProperty(BacnetPropertyIdentifier.DaylightSavingsStatus) as DaylightSavingsStatusProperty;
            int utcOffsetMinutes = utcOffsetProp?.Value ?? 0;
            bool dstActive = dstProp?.Value ?? false;

            // LocalTime = UtcTime - UtcOffsetMinutes + (dst ? 60 : 0) minutes
            var localTime = newDateTime.AddMinutes(-utcOffsetMinutes).AddMinutes(dstActive ? 60 : 0);
            _syncBaseTime = localTime;
        }
    }

    public DateTime GetCurrentDeviceDateTime()
    {
        if (_syncBaseTime.HasValue && _syncSystemTime.HasValue)
        {
            var elapsed = DateTime.UtcNow - _syncSystemTime.Value;
            return _syncBaseTime.Value.Add(elapsed);
        }
        return DateTime.Now; // Default to system local time
    }

    public BacnetBackupState BackupState
    {
        get => GetCapability<BackupRestoreBehaviour>()?.BackupState ?? BacnetBackupState.Idle;
        set
        {
            var cap = GetCapability<BackupRestoreBehaviour>();
            if (cap != null)
            {
                cap.BackupState = value;
            }
        }
    }

    public void StartBackup()
    {
        GetCapability<BackupRestoreBehaviour>()?.StartBackup();
    }

    public void StartRestore()
    {
        GetCapability<BackupRestoreBehaviour>()?.StartRestore();
    }

    public void EndBackup()
    {
        GetCapability<BackupRestoreBehaviour>()?.EndBackup();
    }

    public void EndRestore(BacnetDateTime restoreTime)
    {
        GetCapability<BackupRestoreBehaviour>()?.EndRestore(restoreTime);
    }

    public void CancelBackupRestore(bool isBackup)
    {
        GetCapability<BackupRestoreBehaviour>()?.CancelBackupRestore(isBackup);
    }

    public void TouchBackupActivity()
    {
        GetCapability<BackupRestoreBehaviour>()?.TouchBackupActivity();
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId, 
        BacnetValue? oldValue, 
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.Reliability)
        {
            var reliability = GetProperty<ReliabilityProperty>();
            GetProperty<StatusFlagsProperty>().SetFaultBit(reliability.HasFault);
        }
        else if (propertyId == BacnetPropertyIdentifier.OutOfService)
        {
            GetProperty<StatusFlagsProperty>().SetOutOfServiceBit(IsOutOfService());
        }
    }

    public void RecordRestart(BacnetRestartReason reason)
    {
        GetCapability<DeviceRestartBehaviour>()?.RecordRestart(reason);
    }

    public void AddOrUpdateCovSubscription(BacnetCOVSubscription newSub)
    {
        GetCapability<CovBehaviour>()?.AddOrUpdateCovSubscription(newSub);
    }

    public void CancelCovSubscription(uint processId, BacnetRecipient recipient, BacnetObjectId monitoredId)
    {
        GetCapability<CovBehaviour>()?.CancelCovSubscription(processId, recipient, monitoredId);
    }

    public void CancelCovSubscription(
        uint processId,
        BacnetRecipient recipient,
        BacnetObjectPropertyReference monitoredReference)
    {
        GetCapability<CovBehaviour>()?.Cancel(processId, recipient, monitoredReference);
    }

    public System.Collections.Generic.IReadOnlyList<BacnetCOVSubscription> GetActiveCovSubscriptions()
    {
        return GetCapability<CovBehaviour>()?.GetActiveCovSubscriptions() ?? Array.Empty<BacnetCOVSubscription>();
    }

    public ICovSubscriptionRegistry? GetCovSubscriptionRegistry() => GetCapability<CovBehaviour>();

    public void SyncObjectList()
    {
        var objectIds = _databaseRef.GetAllObjects().Select(o => o.ObjectId).ToArray();
        SetProperty(BacnetPropertyIdentifier.ObjectList, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, objectIds));
        
        var dbRevProp = GetProperty<DatabaseRevisionProperty>();
        SetProperty(BacnetPropertyIdentifier.DatabaseRevision, BacnetValue.FromUnsigned(dbRevProp.Value + 1));
    }

    public void Cleanup()
    {
        foreach (var cap in _capabilities.Values)
        {
            cap.Dispose();
        }
        _capabilities.Clear();
    }

    public System.Collections.Generic.IEnumerable<IDeviceServiceCapability> CleanupAndGetCapabilities()
    {
        var list = _capabilities.Values.ToList();
        // Unregister from owner but do not dispose, since we are moving them to a new DeviceObject
        foreach (var cap in list)
        {
            cap.Unregister();
        }
        _capabilities.Clear();
        return list;
    }
}
