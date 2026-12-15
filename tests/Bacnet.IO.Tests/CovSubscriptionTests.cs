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

public class MockSender : IBacnetSender
{
    public BacnetAddress? LastSentDestination { get; private set; }
    public byte[]? LastSentPayload { get; private set; }

    public void Reset()
    {
        LastSentDestination = null;
        LastSentPayload = null;
    }

    public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload)
    {
        LastSentDestination = destination;
        LastSentPayload = payload.ToArray();
        return Task.CompletedTask;
    }
}

public class CovSubscriptionTests
{
    [Fact]
    public void SubscribeCovCodec_EncodeDecode_ShouldWork()
    {
        var monitoredId = new BacnetObjectId(BacnetObjectType.AnalogInput, 12);
        var request = new BacnetConfirmedServiceRequest.SubscribeCov(
            44, monitoredId, issueConfirmedNotifications: true, lifetime: 3600);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(SubscribeCovCodec.TryEncode(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(SubscribeCovCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(44u, decoded.SubscriberProcessIdentifier);
        Assert.Equal(monitoredId, decoded.MonitoredObjectIdentifier);
        Assert.True(decoded.IssueConfirmedNotifications);
        Assert.Equal(3600u, decoded.Lifetime);
    }

    [Fact]
    public void BacnetCOVSubscriptionCodec_EncodeDecode_ShouldWork()
    {
        var monitoredPropRef = new BacnetObjectPropertyReference(
            new BacnetObjectId(BacnetObjectType.AnalogValue, 1),
            BacnetPropertyIdentifier.PresentValue);
        var recipient = new BacnetRecipient(new BacnetAddress(0, new byte[] { 192, 168, 1, 5 }));
        var subscription = new BacnetCOVSubscription(
            88, recipient, monitoredPropRef, issueConfirmedNotifications: false, timeRemaining: 120, covIncrement: 0.5f);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetCOVSubscriptionCodec.TryEncode(ref writer, subscription));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(BacnetCOVSubscriptionCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(88u, decoded.SubscriberProcessIdentifier);
        Assert.Equal(recipient, decoded.Recipient);
        Assert.Equal(monitoredPropRef.ObjectIdentifier, decoded.MonitoredPropertyReference.ObjectIdentifier);
        Assert.Equal(monitoredPropRef.PropertyIdentifier, decoded.MonitoredPropertyReference.PropertyIdentifier);
        Assert.False(decoded.IssueConfirmedNotifications);
        Assert.Equal(120u, decoded.TimeRemaining);
        Assert.NotNull(decoded.CovIncrement);
        Assert.Equal(0.5f, decoded.CovIncrement.Value);
    }

    [Fact]
    public void UnconfirmedCovNotification_EncodeDecode_ShouldWork()
    {
        var initiatingId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var monitoredId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var values = new[]
        {
            new BacnetPropertyValue(new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue), new[] { BacnetValue.FromReal(23.5f) })
        };

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(CovNotificationCodec.TryEncodeUnconfirmed(ref writer, 10, initiatingId, monitoredId, 60, values));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(CovNotificationCodec.TryDecodeUnconfirmed(ref reader, out var processId, out var devId, out var objId, out var timeRem, out var decodedValues));
        Assert.Equal(10u, processId);
        Assert.Equal(initiatingId, devId);
        Assert.Equal(monitoredId, objId);
        Assert.Equal(60u, timeRem);
        Assert.Single(decodedValues);
        Assert.Equal(BacnetPropertyIdentifier.PresentValue, decodedValues[0].PropertyIdentifier);
        Assert.Equal(23.5f, (float)decodedValues[0].Values.Span[0].RawValue!);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldSendNotification_OnPropertyValueChanged()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Add monitored Analog Input
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var recipient = new BacnetRecipient(new BacnetAddress(0, new byte[] { 10, 0, 0, 100 }));
        var monitoredPropRef = new BacnetObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        var subscription = new BacnetCOVSubscription(123, recipient, monitoredPropRef, false, 0);

        // Register subscription
        devObj.AddOrUpdateCovSubscription(subscription);

        // Modify PresentValue to trigger notification
        var aiObj = db.GetObject(aiId);
        Assert.NotNull(aiObj);
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.6f));

        // Yield execution to allow background Tasks to complete
        await Task.Delay(100);

        // Verify notification was sent
        Assert.NotNull(mockSender.LastSentDestination);
        Assert.Equal(recipient.Address, mockSender.LastSentDestination.Value);
        Assert.NotNull(mockSender.LastSentPayload);

        // Verify payload via synchronous helper to avoid ref struct in async method issue
        VerifyNotificationPayload(mockSender.LastSentPayload, deviceId, aiId, recipient);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldFilterNotification_OnSmallPropertyValueChanged()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Add monitored Analog Input
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var recipient = new BacnetRecipient(new BacnetAddress(0, new byte[] { 10, 0, 0, 100 }));
        var monitoredPropRef = new BacnetObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        var subscription = new BacnetCOVSubscription(123, recipient, monitoredPropRef, false, 0);

        // Register subscription
        devObj.AddOrUpdateCovSubscription(subscription);

        var aiObj = db.GetObject(aiId);
        Assert.NotNull(aiObj);

        // 1. First write (triggers notification because last value was null)
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.6f));
        await Task.Delay(50);
        Assert.NotNull(mockSender.LastSentPayload);
        
        // Reset sender to check if a second notification gets filtered
        var mockSender2 = new MockSender();
        handler.RegisterSender(mockSender2);

        // 2. Write small change (0.2f, below 0.5f COV_Increment)
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.8f));
        await Task.Delay(50);

        // Verify NO notification was sent
        Assert.Null(mockSender2.LastSentPayload);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldSendNotification_OnLargePropertyValueChanged()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Add monitored Analog Input
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var recipient = new BacnetRecipient(new BacnetAddress(0, new byte[] { 10, 0, 0, 100 }));
        var monitoredPropRef = new BacnetObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        var subscription = new BacnetCOVSubscription(123, recipient, monitoredPropRef, false, 0);

        // Register subscription
        devObj.AddOrUpdateCovSubscription(subscription);

        var aiObj = db.GetObject(aiId);
        Assert.NotNull(aiObj);

        // 1. First write
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.6f));
        await Task.Delay(50);
        Assert.NotNull(mockSender.LastSentPayload);

        // Reset sender
        var mockSender2 = new MockSender();
        handler.RegisterSender(mockSender2);

        // 2. Write large change (0.6f, at or above 0.5f COV_Increment)
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(37.2f));
        await Task.Delay(50);

        // Verify notification WAS sent
        Assert.NotNull(mockSender2.LastSentPayload);
        VerifyNotificationPayload(mockSender2.LastSentPayload, deviceId, aiId, recipient);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldUseSubscriptionCovIncrement_WhenOverrideProvided()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Add monitored Analog Input
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var recipient = new BacnetRecipient(new BacnetAddress(0, new byte[] { 10, 0, 0, 100 }));
        var monitoredPropRef = new BacnetObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        
        // Register subscription with small custom COV increment = 0.1f override
        var subscription = new BacnetCOVSubscription(123, recipient, monitoredPropRef, false, 0, covIncrement: 0.1f);
        devObj.AddOrUpdateCovSubscription(subscription);

        var aiObj = db.GetObject(aiId);
        Assert.NotNull(aiObj);

        // 1. First write
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.6f));
        await Task.Delay(50);

        // Reset sender
        var mockSender2 = new MockSender();
        handler.RegisterSender(mockSender2);

        // 2. Write change of 0.2f (below default 0.5f, but above override 0.1f)
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(36.8f));
        await Task.Delay(50);

        // Verify notification WAS sent due to subscription override
        Assert.NotNull(mockSender2.LastSentPayload);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public void SubscribeCovPropertyCodec_EncodeDecode_ShouldWork()
    {
        var monitoredId = new BacnetObjectId(BacnetObjectType.AnalogInput, 3);
        var request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(
            55,
            monitoredId,
            new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
            issueConfirmedNotifications: false,
            lifetime: 120,
            covIncrement: 0.25f);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(SubscribeCovPropertyCodec.TryEncode(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(SubscribeCovPropertyCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(55u, decoded.SubscriberProcessIdentifier);
        Assert.Equal(monitoredId, decoded.MonitoredObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.Description, decoded.MonitoredPropertyIdentifier.PropertyIdentifier);
        Assert.Equal(120u, decoded.Lifetime);
        Assert.Equal(0.25f, decoded.CovIncrement);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_SubscribeCovProperty_ShouldNotifyOnMonitoredPropertyChange()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var remote = new BacnetAddress(0, new byte[] { 10, 0, 0, 100 });
        var subscribeApdu = EncodeSubscribeCovPropertyApdu(
            77,
            aiId,
            BacnetPropertyIdentifier.Description,
            lifetime: 300);

        await handler.HandleIncomingMessageAsync(mockSender, remote, BacnetPduType.ConfirmedRequest, subscribeApdu);
        Assert.NotNull(mockSender.LastSentPayload);

        mockSender.Reset();
        var aiObj = db.GetObject(aiId);
        Assert.NotNull(aiObj);
        aiObj.SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Updated description"));
        await Task.Delay(100);

        Assert.NotNull(mockSender.LastSentPayload);
        VerifyNotificationPayload(mockSender.LastSentPayload, deviceId, aiId, new BacnetRecipient(remote), 77, BacnetPropertyIdentifier.Description);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public async Task DeviceDatabaseHandler_SubscribeCovProperty_Cancel_ShouldStopNotifications()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);
        var remote = new BacnetAddress(0, new byte[] { 10, 0, 0, 100 });

        await handler.HandleIncomingMessageAsync(
            mockSender,
            remote,
            BacnetPduType.ConfirmedRequest,
            EncodeSubscribeCovPropertyApdu(88, aiId, BacnetPropertyIdentifier.Description, lifetime: 300));

        mockSender.Reset();
        await handler.HandleIncomingMessageAsync(
            mockSender,
            remote,
            BacnetPduType.ConfirmedRequest,
            EncodeSubscribeCovCancelApdu(88, aiId, BacnetPropertyIdentifier.Description));

        mockSender.Reset();
        var aiObj = db.GetObject(aiId)!;
        aiObj.SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("After cancel"));
        await Task.Delay(100);
        Assert.Null(mockSender.LastSentPayload);

        handler.Cleanup();
        devObj.Cleanup();
    }

    private static byte[] EncodeSubscribeCovPropertyApdu(
        uint processId,
        BacnetObjectId monitoredId,
        BacnetPropertyIdentifier propertyId,
        uint lifetime)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(
            processId,
            monitoredId,
            new BacnetPropertyReference(propertyId),
            issueConfirmedNotifications: false,
            lifetime: lifetime);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(SubscribeCovPropertyCodec.TryEncode(ref writer, request));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x00;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)BacnetConfirmedServiceChoice.SubscribeCovProperty;
        buffer.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private static byte[] EncodeSubscribeCovCancelApdu(
        uint processId,
        BacnetObjectId monitoredId,
        BacnetPropertyIdentifier propertyId)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(
            processId,
            monitoredId,
            new BacnetPropertyReference(propertyId));

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(SubscribeCovPropertyCodec.TryEncode(ref writer, request));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x00;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)BacnetConfirmedServiceChoice.SubscribeCovProperty;
        buffer.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    [Fact]
    public void ConfirmedCovNotification_EncodeDecode_ShouldWork()
    {
        var initiatingId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var monitoredId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var values = new[]
        {
            new BacnetPropertyValue(new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue), new[] { BacnetValue.FromReal(23.5f) })
        };

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(CovNotificationCodec.TryEncodeConfirmed(ref writer, 10, initiatingId, monitoredId, 60, values));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(CovNotificationCodec.TryDecodeConfirmed(ref reader, out var processId, out var devId, out var objId, out var timeRem, out var decodedValues));
        Assert.Equal(10u, processId);
        Assert.Equal(initiatingId, devId);
        Assert.Equal(monitoredId, objId);
        Assert.Equal(60u, timeRem);
        Assert.Single(decodedValues);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_SubscribeCov_WithConfirmedFlag_SendsConfirmedNotification()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "My Temp Sensor");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var remote = new BacnetAddress(0, new byte[] { 10, 0, 0, 100 });
        var loopback = new ConfirmedCovAckLoopbackSender(handler, remote);
        handler.RegisterSender(loopback);

        var subscribeApdu = EncodeSubscribeCovApdu(42, aiId, issueConfirmed: true, lifetime: 300);

        await handler.HandleIncomingMessageAsync(loopback, remote, BacnetPduType.ConfirmedRequest, subscribeApdu);
        Assert.NotNull(loopback.LastConfirmedNotificationPayload);
        VerifyConfirmedCovNotification(loopback.LastConfirmedNotificationPayload!, deviceId, aiId, 42);

        handler.Cleanup();
        devObj.Cleanup();
    }

    private static byte[] EncodeSubscribeCovApdu(
        uint processId,
        BacnetObjectId monitoredId,
        bool issueConfirmed,
        uint lifetime)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCov(
            processId,
            monitoredId,
            issueConfirmed,
            lifetime);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(SubscribeCovCodec.TryEncode(ref writer, request));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x00;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)BacnetConfirmedServiceChoice.SubscribeCov;
        buffer.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private sealed class ConfirmedCovAckLoopbackSender : IBacnetSender
    {
        private readonly DeviceDatabaseHandler _handler;
        private readonly BacnetAddress _remote;

        public byte[]? LastConfirmedNotificationPayload { get; private set; }

        public ConfirmedCovAckLoopbackSender(DeviceDatabaseHandler handler, BacnetAddress remote)
        {
            _handler = handler;
            _remote = remote;
        }

        public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload)
        {
            if (!BacnetNpduCodec.TryDecode(payload.Span, out _, out int npduConsumed))
                return;

            var apdu = payload.Slice(npduConsumed);
            var pduType = (BacnetPduType)(apdu.Span[0] >> 4);
            if (pduType != BacnetPduType.ConfirmedRequest)
                return;

            if (!BacnetApduCodec.TryDecodeConfirmedRequestHeader(
                    apdu.Span,
                    out byte invokeId,
                    out _,
                    out _,
                    out var serviceChoice,
                    out _,
                    out _,
                    out _,
                    out _))
            {
                return;
            }

            if (serviceChoice != BacnetConfirmedServiceChoice.ConfirmedCovNotification)
                return;

            LastConfirmedNotificationPayload = payload.ToArray();

            var ackFull = BacnetMessageBuilder.BuildWritePropertyAckPayload(
                invokeId,
                BacnetConfirmedServiceChoice.ConfirmedCovNotification)!;
            BacnetNpduCodec.TryDecode(ackFull, out _, out int ackNpduConsumed);
            var ackApdu = ackFull.AsMemory(ackNpduConsumed);
            await _handler.HandleIncomingMessageAsync(this, _remote, BacnetPduType.SimpleAck, ackApdu);
        }
    }

    private static void VerifyConfirmedCovNotification(byte[] payload, BacnetObjectId deviceId, BacnetObjectId aiId, uint expectedProcessId)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload, out var npdu, out int npduConsumed));
        Assert.True(npdu.ExpectingReply);

        var apdu = payload.AsMemory(npduConsumed);
        Assert.Equal(BacnetPduType.ConfirmedRequest, (BacnetPduType)(apdu.Span[0] >> 4));
        Assert.True(BacnetApduCodec.TryDecodeConfirmedRequestHeader(
            apdu.Span,
            out _,
            out _,
            out _,
            out var serviceChoice,
            out int consumed,
            out _,
            out _,
            out _));
        Assert.Equal(BacnetConfirmedServiceChoice.ConfirmedCovNotification, serviceChoice);

        var reader = new BacnetReader(apdu.Span.Slice(consumed));
        Assert.True(CovNotificationCodec.TryDecodeConfirmed(ref reader, out var procId, out var dev, out var obj, out _, out _));
        Assert.Equal(expectedProcessId, procId);
        Assert.Equal(deviceId, dev);
        Assert.Equal(aiId, obj);
    }

    private void VerifyNotificationPayload(
        byte[] payload,
        BacnetObjectId deviceId,
        BacnetObjectId aiId,
        BacnetRecipient recipient,
        uint expectedProcessId = 123,
        BacnetPropertyIdentifier expectedPrimaryProperty = BacnetPropertyIdentifier.PresentValue)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload, out _, out int npduConsumed));
        var apdu = new ReadOnlyMemory<byte>(payload).Slice(npduConsumed);

        Assert.Equal(BacnetPduType.UnconfirmedRequest, (BacnetPduType)(apdu.Span[0] >> 4));
        Assert.Equal((byte)BacnetUnconfirmedServiceChoice.UnconfirmedCovNotification, apdu.Span[1]);

        var reader = new BacnetReader(apdu.Span.Slice(2));
        Assert.True(CovNotificationCodec.TryDecodeUnconfirmed(ref reader, out var procId, out var dev, out var obj, out var remaining, out var vals));
        Assert.Equal(expectedProcessId, procId);
        Assert.Equal(deviceId, dev);
        Assert.Equal(aiId, obj);
        Assert.True(vals.Length >= 1);
        Assert.Equal(expectedPrimaryProperty, vals[0].PropertyIdentifier);
        if (expectedPrimaryProperty == BacnetPropertyIdentifier.PresentValue)
        {
            Assert.Equal(2, vals.Length);
            Assert.Equal(BacnetPropertyIdentifier.StatusFlags, vals[1].PropertyIdentifier);
        }
    }
}

