using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class AnalogHighLowLimitTests
{
    [Fact]
    public void LimitEnable_BitMapping_MatchesBacnetLimitEnable()
    {
        var av = new AnalogValueObject(new BacnetObjectId(BacnetObjectType.AnalogValue, 1));
        var limitEnable = av.GetProperty<LimitEnableProperty>()!;

        limitEnable.SetValue(new BacnetValue(
            BacnetApplicationTags.BitString,
            BacnetLimitEnable.LowLimitEnable.ToBitString(2)));

        Assert.True(limitEnable.LowLimitEnabled);
        Assert.False(limitEnable.HighLimitEnabled);

        limitEnable.SetValue(new BacnetValue(
            BacnetApplicationTags.BitString,
            BacnetLimitEnable.HighLimitEnable.ToBitString(2)));

        Assert.False(limitEnable.LowLimitEnabled);
        Assert.True(limitEnable.HighLimitEnabled);
    }

    [Fact]
    public void LowLimitTransition_RequiresEventDetectionEnable()
    {
        var av = CreateConfiguredAv(detectionEnabled: false, lowLimit: 10f, presentValue: 5f);

        Assert.Equal(BacnetEventState.Normal, GetEventState(av));
    }

    [Fact]
    public void LowLimitTransition_CommitsImmediatelyWhenTimeDelayIsZero()
    {
        var av = CreateConfiguredAv(detectionEnabled: true, lowLimit: 10f, presentValue: 5f);

        Assert.Equal(BacnetEventState.LowLimit, GetEventState(av));
    }

    [Fact]
    public void LimitEnableChange_ReevaluatesCurrentPresentValue()
    {
        var av = CreateConfiguredAv(detectionEnabled: true, lowLimit: 10f, presentValue: 5f, enableLimits: false);

        Assert.Equal(BacnetEventState.Normal, GetEventState(av));

        av.SetProperty(
            BacnetPropertyIdentifier.LimitEnable,
            new BacnetValue(
                BacnetApplicationTags.BitString,
                BacnetLimitEnable.LowLimitEnable.ToBitString(2)));

        Assert.Equal(BacnetEventState.LowLimit, GetEventState(av));
    }

    [Fact]
    public void LowLimitTransition_SendsNotificationToConfiguredAddressRecipient()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        database.AddOrUpdateObject(deviceId, "Test Device");
        var device = (DeviceObject)database.GetObject(deviceId)!;
        device.SynchronizeTime(new DateTime(2026, 7, 20, 12, 0, 0), false);

        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, 1);
        database.AddOrUpdateObject(ncId, "NC 1");
        var nc = (NotificationClassObject)database.GetObject(ncId)!;
        var recipientAddress = new BacnetAddress(0, Convert.FromHexString("C0A8E006BAC0"));
        nc.SetProperty(
            BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
            {
                new BacnetDestination(
                    NotificationClassConstants.AllValidDays,
                    NotificationClassConstants.FullDayFrom,
                    NotificationClassConstants.FullDayTo,
                    new BacnetRecipient(recipientAddress),
                    processIdentifier: 1,
                    issueConfirmedNotifications: false,
                    NotificationClassConstants.AllTransitions)
            }));

        _ = CreateHandler(database, deviceId, out var sender);
        var av = CreateConfiguredAv(
            detectionEnabled: true,
            lowLimit: 10f,
            presentValue: 5f,
            database: database,
            applyPresentValue: true);

        Assert.NotEmpty(sender.Messages);
        Assert.Equal(recipientAddress, sender.Messages[0].Destination);
        int npduConsumed = 0;
        var reader = new BacnetReader(sender.Messages[0].Payload.AsSpan(npduConsumed + 2));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref reader, out var notification));
        Assert.NotNull(notification);
        Assert.Equal(BacnetEventState.LowLimit, notification!.ToState);
    }

    [Fact]
    public void DefaultLimits_UseMinAndMaxPresValue()
    {
        var av = new AnalogValueObject(new BacnetObjectId(BacnetObjectType.AnalogValue, 1));

        Assert.Equal(-100f, av.GetProperty<LowLimitProperty>()!.Value);
        Assert.Equal(100f, av.GetProperty<HighLimitProperty>()!.Value);
    }

    private static AnalogValueObject CreateConfiguredAv(
        bool detectionEnabled,
        float lowLimit,
        float presentValue,
        bool enableLimits = true,
        BacnetObjectDatabase? database = null,
        bool applyPresentValue = true)
    {
        if (database != null)
        {
            database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.AnalogValue, 1), "AV 1");
        }

        var av = database?.GetObject(new BacnetObjectId(BacnetObjectType.AnalogValue, 1)) as AnalogValueObject
            ?? new AnalogValueObject(new BacnetObjectId(BacnetObjectType.AnalogValue, 1));

        av.SetProperty(
            BacnetPropertyIdentifier.EventDetectionEnable,
            BacnetValue.FromBoolean(detectionEnabled));
        av.SetProperty(BacnetPropertyIdentifier.LowLimit, BacnetValue.FromReal(lowLimit));
        av.SetProperty(BacnetPropertyIdentifier.HighLimit, BacnetValue.FromReal(100f));

        if (enableLimits)
        {
            av.SetProperty(
                BacnetPropertyIdentifier.LimitEnable,
                new BacnetValue(
                    BacnetApplicationTags.BitString,
                    BacnetLimitEnable.LowLimitEnable.ToBitString(2)));
        }

        if (applyPresentValue)
        {
            av.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(presentValue));
        }

        return av;
    }

    private static DeviceDatabaseHandler CreateHandler(
        BacnetObjectDatabase database,
        BacnetObjectId deviceId,
        out CollectingMockSender sender)
    {
        sender = new CollectingMockSender();
        var handler = new DeviceDatabaseHandler(NullLogger.Instance, database, deviceId);
        handler.RegisterSender(sender);
        return handler;
    }

    private static BacnetEventState GetEventState(AnalogValueObject av)
    {
        var raw = av.GetProperty<EventStateProperty>()!.GetValue().RawValue;
        return raw is uint u ? (BacnetEventState)u : BacnetEventState.Normal;
    }

    private sealed class CollectingMockSender : IBacnetSender
    {
        public System.Collections.Generic.List<SentMessage> Messages { get; } = new();

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            Messages.Add(new SentMessage(destination, payload.ToArray()));
            return Task.CompletedTask;
        }
    }

    private sealed class SentMessage
    {
        public SentMessage(BacnetAddress destination, byte[] payload)
        {
            Destination = destination;
            Payload = payload;
        }

        public BacnetAddress Destination { get; }
        public byte[] Payload { get; }
    }
}
