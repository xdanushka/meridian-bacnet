using System;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.Properties;
using Bacnet.Core;
using Xunit;

namespace Bacnet.IO.Tests;

public class DeviceServicesSupportedTests
{
    [Fact]
    public void BaseDevice_AdvertisesCoreObjectAccessServices()
    {
        var flags = GetFlags();

        Assert.True(flags.HasFlag(BacnetServicesSupported.WhoIs));
        Assert.True(flags.HasFlag(BacnetServicesSupported.IAm));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WhoHas));
        Assert.True(flags.HasFlag(BacnetServicesSupported.IHave));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ReadProperty));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ReadPropertyMultiple));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WriteProperty));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ReadRange));
    }

    [Fact]
    public void EventNotificationBehaviour_AdvertisesEventNotificationServices()
    {
        var flags = GetFlags(new EventNotificationBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.UnconfirmedEventNotification));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ConfirmedEventNotification));
    }

    [Fact]
    public void BaseDevice_DoesNotAdvertiseEventNotificationsWithoutCapability()
    {
        var flags = GetFlags();
        Assert.False(flags.HasFlag(BacnetServicesSupported.UnconfirmedEventNotification));
        Assert.False(flags.HasFlag(BacnetServicesSupported.ConfirmedEventNotification));
    }

    [Fact]
    public void FullyCapableDevice_AdvertisesAllImplementedOptionalServices()
    {
        var flags = GetFlags(
            new EventNotificationBehaviour(),
            new AlarmManagementBehaviour(),
            new TimeSyncBehaviour(),
            new BackupRestoreBehaviour(),
            new CovBehaviour(),
            new DeviceRestartBehaviour(),
            new ObjectManagementBehaviour(),
            new DeviceCommunicationControlBehaviour(),
            new TextMessageBehaviour(),
            new WhoAmIBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.TimeSynchronization));
        Assert.True(flags.HasFlag(BacnetServicesSupported.UtcTimeSynchronization));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ReinitializeDevice));
        Assert.True(flags.HasFlag(BacnetServicesSupported.AtomicReadFile));
        Assert.True(flags.HasFlag(BacnetServicesSupported.AtomicWriteFile));
        Assert.True(flags.HasFlag(BacnetServicesSupported.SubscribeCov));
        Assert.True(flags.HasFlag(BacnetServicesSupported.SubscribeCovProperty));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ConfirmedCovNotification));
        Assert.True(flags.HasFlag(BacnetServicesSupported.UnconfirmedCovNotification));
        Assert.True(flags.HasFlag(BacnetServicesSupported.UnconfirmedEventNotification));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ConfirmedEventNotification));
        Assert.True(flags.HasFlag(BacnetServicesSupported.AcknowledgeAlarm));
        Assert.True(flags.HasFlag(BacnetServicesSupported.GetAlarmSummary));
        Assert.True(flags.HasFlag(BacnetServicesSupported.GetEnrollmentSummary));
        Assert.True(flags.HasFlag(BacnetServicesSupported.GetEventInformation));
        Assert.True(flags.HasFlag(BacnetServicesSupported.CreateObject));
        Assert.True(flags.HasFlag(BacnetServicesSupported.DeleteObject));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WritePropertyMultiple));
        Assert.True(flags.HasFlag(BacnetServicesSupported.AddListElement));
        Assert.True(flags.HasFlag(BacnetServicesSupported.RemoveListElement));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WhoHas));
        Assert.True(flags.HasFlag(BacnetServicesSupported.IHave));
        Assert.True(flags.HasFlag(BacnetServicesSupported.DeviceCommunicationControl));
        Assert.True(flags.HasFlag(BacnetServicesSupported.ConfirmedTextMessage));
        Assert.True(flags.HasFlag(BacnetServicesSupported.UnconfirmedTextMessage));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WhoAmI));
        Assert.True(flags.HasFlag(BacnetServicesSupported.YouAre));
    }

    [Fact]
    public void FullyCapableDevice_DoesNotAdvertiseUnimplementedServices()
    {
        var flags = GetFlags(
            new EventNotificationBehaviour(),
            new AlarmManagementBehaviour(),
            new TimeSyncBehaviour(),
            new BackupRestoreBehaviour(),
            new CovBehaviour(),
            new DeviceRestartBehaviour());

        Assert.False(flags.HasFlag(BacnetServicesSupported.ConfirmedCovNotificationMultiple));
        Assert.False(flags.HasFlag(BacnetServicesSupported.SubscribeCovPropertyMultiple));
    }

    [Fact]
    public void ObjectManagementBehaviour_AdvertisesCreateAndDeleteObject()
    {
        var flags = GetFlags(new ObjectManagementBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.CreateObject));
        Assert.True(flags.HasFlag(BacnetServicesSupported.DeleteObject));
        Assert.True(flags.HasFlag(BacnetServicesSupported.WritePropertyMultiple));
        Assert.True(flags.HasFlag(BacnetServicesSupported.AddListElement));
        Assert.True(flags.HasFlag(BacnetServicesSupported.RemoveListElement));
    }

    [Fact]
    public void DeviceCommunicationControlBehaviour_AdvertisesService()
    {
        var flags = GetFlags(new DeviceCommunicationControlBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.DeviceCommunicationControl));
    }

    [Fact]
    public void TextMessageBehaviour_AdvertisesConfirmedAndUnconfirmed()
    {
        var flags = GetFlags(new TextMessageBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.ConfirmedTextMessage));
        Assert.True(flags.HasFlag(BacnetServicesSupported.UnconfirmedTextMessage));
    }

    [Fact]
    public void WhoAmIBehaviour_AdvertisesWhoAmIAndYouAre()
    {
        var flags = GetFlags(new WhoAmIBehaviour());

        Assert.True(flags.HasFlag(BacnetServicesSupported.WhoAmI));
        Assert.True(flags.HasFlag(BacnetServicesSupported.YouAre));
    }

    [Fact]
    public void ProtocolServicesSupported_BitNamesAlignWithWireBitIndices()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var device = new DeviceObject(deviceId, database, new IDeviceServiceCapability[]
        {
            new EventNotificationBehaviour(),
            new TimeSyncBehaviour(),
            new BackupRestoreBehaviour(),
            new CovBehaviour(),
            new DeviceRestartBehaviour()
        });

        var prop = device.GetProperty<ProtocolServicesSupportedProperty>()!;
        var bitNames = prop.GetBitNames();

        Assert.Equal(49, bitNames.Length);
        Assert.Equal(string.Empty, bitNames[13]); // bit 13 is unused in BACnet

        foreach (var service in Enum.GetValues<BacnetServicesSupported>())
        {
            if (service == BacnetServicesSupported.None)
                continue;

            ulong flagVal = (ulong)service;
            if ((flagVal & (flagVal - 1)) != 0)
                continue;

            int bitIndex = System.Numerics.BitOperations.TrailingZeroCount(flagVal);
            Assert.Equal(service.ToString(), bitNames[bitIndex]);
        }
    }

    private static BacnetServicesSupported GetFlags(params IDeviceServiceCapability[] capabilities)
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var device = new DeviceObject(deviceId, database, capabilities);
        var raw = device.GetProperty<ProtocolServicesSupportedProperty>()!.GetValue().RawValue;
        return ((BacnetBitString)raw!).ToFlags<BacnetServicesSupported>();
    }
}
