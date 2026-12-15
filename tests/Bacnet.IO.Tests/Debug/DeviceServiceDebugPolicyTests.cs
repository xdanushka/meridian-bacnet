using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Debug;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests.Debug;

public class DeviceServiceDebugPolicyTests
{
    [Fact]
    public async Task ReadPropertyMultiple_WhenPolicyDisabled_ReturnsServiceNotSupported()
    {
        var (handler, mockSender, aiId) = CreateHandler(disableReadPropertyMultiple: true);
        var apdu = EncodeReadPropertyMultipleRequestApdu(aiId, invokeId: 11);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            TestSourceAddress,
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.Reject, mockSender.LastSentPduType);
    }

    [Fact]
    public async Task ReadPropertyMultiple_WhenPolicyDisabled_ReadPropertyStillWorks()
    {
        var (handler, mockSender, aiId) = CreateHandler(disableReadPropertyMultiple: true);
        var apdu = EncodeReadPropertyRequestApdu(
            new BacnetConfirmedServiceRequest.ReadProperty(aiId, BacnetPropertyIdentifier.PresentValue, null),
            invokeId: 12);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            TestSourceAddress,
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);
    }

    [Fact]
    public async Task ReadPropertyMultiple_WhenPolicyEnabled_ReturnsComplexAck()
    {
        var (handler, mockSender, aiId) = CreateHandler(disableReadPropertyMultiple: false);
        var apdu = EncodeReadPropertyMultipleRequestApdu(aiId, invokeId: 13);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            TestSourceAddress,
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);
    }

    private static (DeviceDatabaseHandler Handler, PolicyMockSender Sender, BacnetObjectId AiId) CreateHandler(bool disableReadPropertyMultiple)
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>()));
        database.AddOrUpdateObject(aiId, "AI-1");

        var policy = new DeviceServiceDebugPolicy
        {
            IsReadPropertyMultipleDisabled = disableReadPropertyMultiple
        };

        var handler = new DeviceDatabaseHandler(
            NullLogger<DeviceDatabaseHandler>.Instance,
            database,
            devId,
            serviceDebugPolicy: policy);
        var mockSender = new PolicyMockSender();
        handler.RegisterSender(mockSender);
        return (handler, mockSender, aiId);
    }

    private static BacnetAddress TestSourceAddress =>
        new(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 });

    private static byte[] EncodeReadPropertyRequestApdu(BacnetConfirmedServiceRequest.ReadProperty req, byte invokeId)
    {
        var body = new byte[256];
        var writer = new BacnetWriter(body);
        Assert.True(ReadProperty.TryEncode(ref writer, req));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = invokeId;
        apdu[3] = 0x0C;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private static byte[] EncodeReadPropertyMultipleRequestApdu(BacnetObjectId objectId, byte invokeId)
    {
        var req = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(new[]
        {
            new ReadAccessSpecification(objectId, new[]
            {
                new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue)
            })
        });

        var body = new byte[2048];
        var writer = new BacnetWriter(body);
        Assert.True(ReadPropertyMultiple.TryEncode(ref writer, req));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = invokeId;
        apdu[3] = 0x0E;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private sealed class PolicyMockSender : IBacnetSender
    {
        public byte[]? LastSentPayload { get; private set; }
        public BacnetPduType LastSentPduType { get; private set; }

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            LastSentPayload = payload.ToArray();
            if (LastSentPayload.Length > 0)
            {
                LastSentPduType = (BacnetPduType)(LastSentPayload[0] >> 4);
            }
            return Task.CompletedTask;
        }
    }
}
