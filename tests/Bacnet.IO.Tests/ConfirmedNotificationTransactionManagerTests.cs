using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Runtime;
using Bacnet.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class ConfirmedNotificationTransactionManagerTests
{
    [Fact]
    public async Task SendConfirmedAsync_CompletesWhenSimpleAckReceived()
    {
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 0, 10 });
        var manager = new ConfirmedNotificationTransactionManager(NullLogger.Instance);
        var sender = new RecordingSender();

        var device = CreateDevice(apduTimeoutMs: 500, maxRetries: 0);
        byte invokeId = 7;
        var payload = CreateConfirmedCovPayload(invokeId);

        var sendTask = manager.SendConfirmedAsync(
            sender,
            device,
            remote,
            payload,
            invokeId,
            BacnetConfirmedServiceChoice.ConfirmedCovNotification);

        Assert.Equal(1, sender.SendCount);
        var ackApdu = BuildSimpleAckApdu(invokeId, BacnetConfirmedServiceChoice.ConfirmedCovNotification);
        Assert.True(manager.TryHandleIncoming(remote, BacnetPduType.SimpleAck, ackApdu));

        Assert.True(await sendTask);
    }

    [Fact]
    public async Task SendConfirmedAsync_RetriesUntilAckReceived()
    {
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 0, 11 });
        var manager = new ConfirmedNotificationTransactionManager(NullLogger.Instance);
        var sender = new RecordingSender();

        // 250 ms leaves room to deliver the ack before a third send, even when the test
        // host is busy (the suites run for several target frameworks in parallel).
        var device = CreateDevice(apduTimeoutMs: 250, maxRetries: 2);
        byte invokeId = 9;
        var payload = CreateConfirmedCovPayload(invokeId);

        var sendTask = manager.SendConfirmedAsync(
            sender,
            device,
            remote,
            payload,
            invokeId,
            BacnetConfirmedServiceChoice.ConfirmedCovNotification);

        await WaitForSendCountAsync(sender, expected: 1);
        await WaitForSendCountAsync(sender, expected: 2);

        var ackApdu = BuildSimpleAckApdu(invokeId, BacnetConfirmedServiceChoice.ConfirmedCovNotification);
        Assert.True(manager.TryHandleIncoming(remote, BacnetPduType.SimpleAck, ackApdu));

        Assert.True(await sendTask);
        Assert.Equal(2, sender.SendCount);
    }

    private static async Task WaitForSendCountAsync(RecordingSender sender, int expected)
    {
        for (int i = 0; i < 100 && sender.SendCount < expected; i++)
            await Task.Delay(10);

        Assert.Equal(expected, sender.SendCount);
    }

    [Fact]
    public async Task SendConfirmedAsync_ReturnsFalseAfterRetriesExhausted()
    {
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 0, 12 });
        var manager = new ConfirmedNotificationTransactionManager(NullLogger.Instance);
        var sender = new RecordingSender();

        var device = CreateDevice(apduTimeoutMs: 20, maxRetries: 1);
        byte invokeId = 3;
        var payload = CreateConfirmedCovPayload(invokeId);

        var result = await manager.SendConfirmedAsync(
            sender,
            device,
            remote,
            payload,
            invokeId,
            BacnetConfirmedServiceChoice.ConfirmedCovNotification);

        Assert.False(result);
        Assert.Equal(2, sender.SendCount);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_RoutesSimpleAckToConfirmedNotificationManager()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 700);
        db.AddOrUpdateObject(deviceId, "Device");
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        db.AddOrUpdateObject(aiId, "AI-1");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var loopback = new ConfirmedNotificationLoopbackSender(handler);
        handler.RegisterSender(loopback);

        var remote = new BacnetAddress(0, new byte[] { 10, 0, 0, 50 });
        var subscribeApdu = EncodeSubscribeCovApdu(42, aiId, issueConfirmed: true, lifetime: 120);

        await handler.HandleIncomingMessageAsync(loopback, remote, BacnetPduType.ConfirmedRequest, subscribeApdu);

        Assert.True(loopback.LastConfirmedCovAckHandled);
        handler.Cleanup();
    }

    private static DeviceObject CreateDevice(uint apduTimeoutMs, uint maxRetries)
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(deviceId, "Device");
        var device = (DeviceObject)database.GetObject(deviceId)!;
        device.SetProperty(BacnetPropertyIdentifier.ApduTimeout, BacnetValue.FromUnsigned(apduTimeoutMs));
        device.SetProperty(BacnetPropertyIdentifier.NumberOfApduRetries, BacnetValue.FromUnsigned(maxRetries));
        return device;
    }

    private static byte[] CreateConfirmedCovPayload(byte invokeId)
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var values = new[]
        {
            new BacnetPropertyValue(
                new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue),
                new[] { BacnetValue.FromReal(1f) })
        };

        return BacnetMessageBuilder.BuildConfirmedCovNotificationPayload(
            invokeId,
            1,
            deviceId,
            aiId,
            60,
            values)!;
    }

    private static byte[] BuildSimpleAckApdu(byte invokeId, BacnetConfirmedServiceChoice serviceChoice)
    {
        var full = BacnetMessageBuilder.BuildWritePropertyAckPayload(invokeId, serviceChoice)!;
        int npduConsumed = 0;
        return full.AsSpan(npduConsumed).ToArray();
    }

    private static byte[] EncodeSubscribeCovApdu(uint processId, BacnetObjectId monitoredId, bool issueConfirmed, uint lifetime)
    {
        var request = new Bacnet.Core.Services.BacnetConfirmedServiceRequest.SubscribeCov(
            processId,
            monitoredId,
            issueConfirmed,
            lifetime);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(Bacnet.IO.Codecs.SubscribeCovCodec.TryEncode(ref writer, request));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x00;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)BacnetConfirmedServiceChoice.SubscribeCov;
        buffer.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private sealed class RecordingSender : IBacnetSender
    {
        public int SendCount { get; private set; }

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            SendCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class ConfirmedNotificationLoopbackSender : IBacnetSender
    {
        private readonly DeviceDatabaseHandler _handler;
        public bool LastConfirmedCovAckHandled { get; private set; }

        public ConfirmedNotificationLoopbackSender(DeviceDatabaseHandler handler)
        {
            _handler = handler;
        }

        public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            int npduConsumed = 0;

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

            var ackApdu = BuildSimpleAckApdu(invokeId, serviceChoice);
            LastConfirmedCovAckHandled = await _handler.HandleIncomingMessageAsync(
                this,
                destination,
                BacnetPduType.SimpleAck,
                ackApdu);
        }
    }
}
