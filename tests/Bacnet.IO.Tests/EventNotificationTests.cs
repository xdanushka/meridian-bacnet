using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class EventNotificationTests
{
    [Fact]
    public void UnconfirmedEventNotificationCodec_RoundTrip_OutOfRange_ShouldWork()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var eventObjectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var ts = new BacnetTimeStamp(new BacnetDateTime(new BacnetDate(126, 6, 28, 7), new BacnetTime(12, 34, 56, 0)));
        var sf = BacnetBitString.FromBits(new[] { false, false, false, false });
        var eventValues = BacnetNotificationParameters.CreateOutOfRange(100.5f, sf, 2.0f, 95.0f);

        var request = new BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification(
            processIdentifier: 9,
            initiatingDeviceIdentifier: deviceId,
            eventObjectIdentifier: eventObjectId,
            timestamp: ts,
            notificationClass: 1,
            priority: 64,
            eventType: BacnetEventType.OutOfRange,
            notifyType: BacnetNotifyType.Alarm,
            toState: BacnetEventState.HighLimit,
            messageText: "Test alarm!",
            ackRequired: true,
            fromState: null,
            eventValues: eventValues
        );

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(EventNotificationCodec.TryEncodeUnconfirmed(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(9u, decoded.ProcessIdentifier);
        Assert.Equal(deviceId, decoded.InitiatingDeviceIdentifier);
        Assert.Equal(eventObjectId, decoded.EventObjectIdentifier);
        Assert.Equal(ts, decoded.Timestamp);
        Assert.Equal(1u, decoded.NotificationClass);
        Assert.Equal(64, decoded.Priority);
        Assert.Equal(BacnetEventType.OutOfRange, decoded.EventType);
        Assert.Equal(BacnetNotifyType.Alarm, decoded.NotifyType);
        Assert.Equal(BacnetEventState.HighLimit, decoded.ToState);
        Assert.Equal("Test alarm!", decoded.MessageText);
        Assert.True(decoded.AckRequired);
        Assert.NotNull(decoded.EventValues);
        Assert.Equal(BacnetEventParameterChoice.OutOfRange, decoded.EventValues.Choice);
        Assert.Equal(100.5f, decoded.EventValues.ExceedingValue);
        Assert.Equal(2.0f, decoded.EventValues.Deadband);
        Assert.Equal(95.0f, decoded.EventValues.ExceededLimit);
    }

    [Fact]
    public void ConfirmedEventNotificationCodec_RoundTrip_ToNormalMessageText_ShouldWork()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var eventObjectId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 1);
        var ts = new BacnetTimeStamp(new BacnetDateTime(new BacnetDate(126, 7, 19, 7), new BacnetTime(22, 34, 50, 22)));

        var request = new BacnetConfirmedServiceRequest.ConfirmedEventNotification(
            processIdentifier: 1,
            initiatingDeviceIdentifier: deviceId,
            eventObjectIdentifier: eventObjectId,
            timestamp: ts,
            notificationClass: 1,
            priority: 64,
            eventType: BacnetEventType.OutOfRange,
            notifyType: BacnetNotifyType.Alarm,
            toState: BacnetEventState.Normal,
            messageText: "normal",
            ackRequired: false,
            fromState: null,
            eventValues: null);

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(EventNotificationCodec.TryEncodeConfirmed(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(EventNotificationCodec.TryDecodeConfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal("normal", decoded.MessageText);
        Assert.Equal(BacnetEventState.Normal, decoded.ToState);
        Assert.Null(decoded.EventValues);
    }

    [Fact]
    public void ContextCharacterString_LengthSixOrSevenOctets_UsesExtendedLengthNotStructuralTag()
    {
        var buffer = new byte[32];
        var writer = new BacnetWriter(buffer);

        Assert.True(writer.TryWriteContextCharacterString(7, "12345"));
        Assert.Equal(0x7D, buffer[0]);
        Assert.Equal(0x06, buffer[1]);

        writer = new BacnetWriter(buffer);
        Assert.True(writer.TryWriteContextCharacterString(7, "normal"));
        Assert.Equal(0x7D, buffer[0]);
        Assert.Equal(0x07, buffer[1]);
        Assert.Equal(0x00, buffer[2]);
        Assert.Equal("normal", System.Text.Encoding.UTF8.GetString(buffer.AsSpan(3, 6)));
    }

    [Fact]
    public void ConfirmedEventNotificationCodec_RoundTrip_ChangeOfState_ShouldWork()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 102);
        var eventObjectId = new BacnetObjectId(BacnetObjectType.BinaryInput, 2);
        var ts = new BacnetTimeStamp(new BacnetDateTime(new BacnetDate(126, 6, 28, 7), new BacnetTime(12, 34, 56, 0)));
        var sf = BacnetBitString.FromBits(new[] { false, false, false, false });
        var eventValues = BacnetNotificationParameters.CreateChangeOfState(1, sf); // NewState = Active (1)

        var request = new BacnetConfirmedServiceRequest.ConfirmedEventNotification(
            processIdentifier: 10,
            initiatingDeviceIdentifier: deviceId,
            eventObjectIdentifier: eventObjectId,
            timestamp: ts,
            notificationClass: 2,
            priority: 128,
            eventType: BacnetEventType.ChangeOfState,
            notifyType: BacnetNotifyType.Alarm,
            toState: BacnetEventState.Offnormal,
            messageText: "Test COS Alarm!",
            ackRequired: false,
            fromState: null,
            eventValues: eventValues
        );

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(EventNotificationCodec.TryEncodeConfirmed(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(EventNotificationCodec.TryDecodeConfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(10u, decoded.ProcessIdentifier);
        Assert.Equal(deviceId, decoded.InitiatingDeviceIdentifier);
        Assert.Equal(eventObjectId, decoded.EventObjectIdentifier);
        Assert.Equal(ts, decoded.Timestamp);
        Assert.Equal(2u, decoded.NotificationClass);
        Assert.Equal(128, decoded.Priority);
        Assert.Equal(BacnetEventType.ChangeOfState, decoded.EventType);
        Assert.Equal(BacnetNotifyType.Alarm, decoded.NotifyType);
        Assert.Equal(BacnetEventState.Offnormal, decoded.ToState);
        Assert.Equal("Test COS Alarm!", decoded.MessageText);
        Assert.False(decoded.AckRequired);
        Assert.NotNull(decoded.EventValues);
        Assert.Equal(BacnetEventParameterChoice.ChangeOfState, decoded.EventValues.Choice);
        Assert.Equal(1u, decoded.EventValues.NewState);
    }

    [Fact]
    public void UnconfirmedEventNotificationCodec_RoundTrip_BufferReady_ShouldWork()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var eventObjectId = new BacnetObjectId(BacnetObjectType.TrendLog, 1);
        var ts = new BacnetTimeStamp(new BacnetDateTime(new BacnetDate(126, 6, 28, 7), new BacnetTime(12, 34, 56, 0)));
        var eventValues = BacnetNotificationParameters.CreateBufferReady(10, 25);

        var request = new BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification(
            processIdentifier: 9,
            initiatingDeviceIdentifier: deviceId,
            eventObjectIdentifier: eventObjectId,
            timestamp: ts,
            notificationClass: 1,
            priority: 64,
            eventType: BacnetEventType.BufferReady,
            notifyType: BacnetNotifyType.Event,
            toState: BacnetEventState.Offnormal,
            messageText: "Buffer ready",
            ackRequired: false,
            fromState: null,
            eventValues: eventValues);

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(EventNotificationCodec.TryEncodeUnconfirmed(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(BacnetEventType.BufferReady, decoded.EventType);
        Assert.NotNull(decoded.EventValues);
        Assert.Equal(BacnetEventParameterChoice.BufferReady, decoded.EventValues.Choice);
        Assert.Equal(10u, decoded.EventValues.BufferReadyNotificationThreshold);
        Assert.Equal(25u, decoded.EventValues.BufferReadyPreviousNotificationCount);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldRouteBufferReady_WhenTrendLogThresholdReached()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        db.AddOrUpdateObject(deviceId, "Test Device");

        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "Analog Input 1");
        var ai = db.GetObject(aiId)!;

        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 1);
        db.AddOrUpdateObject(tlId, "Trend Log 1");
        var tl = (TrendLogObject)db.GetObject(tlId)!;
        tl.SetProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue)));
        tl.SetProperty(BacnetPropertyIdentifier.NotificationClass, BacnetValue.FromUnsigned(1));
        tl.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
        tl.SetProperty(BacnetPropertyIdentifier.NotificationThreshold, BacnetValue.FromUnsigned(2));

        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, 1);
        db.AddOrUpdateObject(ncId, "Notification Class 1");
        var nc = db.GetObject(ncId) as NotificationClassObject;

        var testAddr = new BacnetAddress(0, new byte[] { 192, 168, 0, 22, 186, 192 });
        var recipient = new BacnetRecipient(testAddr);
        var validDays = BacnetBitString.FromBits(new[] { true, true, true, true, true, true, true });
        var dest = new BacnetDestination(validDays, new BacnetTime(0, 0, 0, 0), new BacnetTime(23, 59, 59, 99),
            recipient, 42, issueConfirmedNotifications: false,
            BacnetBitString.FromBits(new[] { true, true, true }));
        nc!.SetProperty(BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest }));

        var handler = new DeviceDatabaseHandler(NullLogger.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(1f));
        tl.PerformLogRecord();
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(2f));
        tl.PerformLogRecord();

        await Task.Delay(50);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.True(BacnetNpduCodec.TryDecode(mockSender.LastSentPayload, out _, out int npduConsumed));
        var apduReader = new BacnetReader(mockSender.LastSentPayload.AsSpan(npduConsumed + 2));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref apduReader, out var notification));
        Assert.NotNull(notification);
        Assert.Equal(BacnetEventType.BufferReady, notification.EventType);
        Assert.Equal(tlId, notification.EventObjectIdentifier);
        Assert.NotNull(notification.EventValues);
        Assert.Equal(2u, notification.EventValues.BufferReadyNotificationThreshold);
        Assert.Equal(0u, notification.EventValues.BufferReadyPreviousNotificationCount);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldRouteEventNotification_WhenStateChanges()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        
        // Register objects
        db.AddOrUpdateObject(deviceId, "Test Device", "Test Decription");
        var device = db.GetObject(deviceId) as DeviceObject;

        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "Analog Input 1", "Analog Input 1");
        var ai = db.GetObject(aiId) as AnalogInputObject;
        ai.SetProperty(BacnetPropertyIdentifier.NotificationClass, BacnetValue.FromUnsigned(1));

        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, 1);
        db.AddOrUpdateObject(ncId, "Notification Class 1", "Notification Class 1");
        var nc = db.GetObject(ncId) as NotificationClassObject;
        
        // Add recipient: UDP address 192.168.0.22, Process ID 42
        var testAddr = new BacnetAddress(0, new byte[] { 192, 168, 0, 22, 186, 192 }); // IP 192.168.0.22, Port 47808
        var recipient = new BacnetRecipient(testAddr);
        var validDays = BacnetBitString.FromBits(new[] { true, true, true, true, true, true, true }); // all days valid
        var fromTime = new BacnetTime(0, 0, 0, 0);
        var toTime = new BacnetTime(23, 59, 59, 99);
        var transitions = BacnetBitString.FromBits(new[] { true, true, true }); // To-OffNormal, To-Fault, To-Normal
        var dest = new BacnetDestination(validDays, fromTime, toTime, recipient, 42, issueConfirmedNotifications: false, transitions);
        nc.SetProperty(BacnetPropertyIdentifier.RecipientList, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest }));

        var handler = new DeviceDatabaseHandler(NullLogger.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        // Act: change EventState to HighLimit
        ai.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.HighLimit));

        // Yield execution to allow async tasks to run
        await Task.Delay(50);

        // Assert: mockSender should have sent a notification to testAddr
        Assert.NotNull(mockSender.LastSentDestination);
        Assert.Equal(testAddr, mockSender.LastSentDestination.Value);
        Assert.NotNull(mockSender.LastSentPayload);

        VerifyEventNotificationPayload(mockSender.LastSentPayload, deviceId, aiId, testAddr);
    }

    private void VerifyEventNotificationPayload(byte[] payload, BacnetObjectId deviceId, BacnetObjectId aiId, BacnetAddress testAddr)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload, out _, out int npduConsumed));
        
        // APDU starts at npduConsumed.
        // Verify APDU type is Unconfirmed Request
        byte pduType = (byte)(payload[npduConsumed] >> 4);
        Assert.Equal((byte)BacnetPduType.UnconfirmedRequest, pduType);

        // Verify service choice is UnconfirmedEventNotification (3)
        byte serviceChoice = payload[npduConsumed + 1];
        Assert.Equal((byte)BacnetUnconfirmedServiceChoice.UnconfirmedEventNotification, serviceChoice);

        var apduReader = new BacnetReader(payload.AsSpan(npduConsumed + 2));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref apduReader, out var notification));
        Assert.NotNull(notification);
        Assert.Equal(42u, notification.ProcessIdentifier);
        Assert.Equal(deviceId, notification.InitiatingDeviceIdentifier);
        Assert.Equal(aiId, notification.EventObjectIdentifier);
        Assert.Equal(1u, notification.NotificationClass);
        Assert.Equal(BacnetEventType.OutOfRange, notification.EventType);
        Assert.Equal(BacnetEventState.HighLimit, notification.ToState);
    }
}
