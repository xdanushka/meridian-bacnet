using System;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class WritePropertyMultipleTests
{
    [Fact]
    public void WritePropertyMultipleCodec_RoundTrips()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var request = new BacnetConfirmedServiceRequest.WritePropertyMultiple(new[]
        {
            new WriteAccessSpecification(objectId, new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                    BacnetValue.FromString("AV-1")),
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
                    BacnetValue.FromString("Written by WPM"))
            })
        });

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(WritePropertyMultiple.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(WritePropertyMultiple.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(1, decoded.ListOfWriteAccessSpecifications.Length);
        Assert.Equal(objectId, decoded.ListOfWriteAccessSpecifications.Span[0].ObjectIdentifier);
        Assert.Equal(2, decoded.ListOfWriteAccessSpecifications.Span[0].ListOfProperties.Length);
        Assert.Equal("AV-1", decoded.ListOfWriteAccessSpecifications.Span[0].ListOfProperties.Span[0].Values.Span[0].RawValue);
        Assert.Equal("Written by WPM", decoded.ListOfWriteAccessSpecifications.Span[0].ListOfProperties.Span[1].Values.Span[0].RawValue);
    }

    [Fact]
    public void WritePropertyMultipleErrorCodec_RoundTrips()
    {
        var error = new WritePropertyMultipleError(
            new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject),
            new BacnetObjectPropertyReference(
                new BacnetObjectId(BacnetObjectType.AnalogInput, 99),
                BacnetPropertyIdentifier.PresentValue));

        var buffer = new byte[128];
        var writer = new BacnetWriter(buffer);
        Assert.True(WritePropertyMultipleErrorCodec.TryEncode(ref writer, error));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(WritePropertyMultipleErrorCodec.TryDecode(ref reader, out var decoded));
        Assert.Equal(error.Error, decoded.Error);
        Assert.Equal(error.FirstFailedWriteAttempt, decoded.FirstFailedWriteAttempt);
    }

    [Fact]
    public async Task Server_TwoPropertyWrite_SimpleAckAndValuesInDatabase()
    {
        var (database, handler, sender, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(objectId, "AV-1");

        await SendConfirmedAsync(handler, sender, TwoPropertyWrite(objectId, "Renamed", "New description"));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        Assert.Equal("Renamed", database.GetObject(objectId)!.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)!.Value.RawValue);
        Assert.Equal("New description", database.GetObject(objectId)!.GetPropertyValue(BacnetPropertyIdentifier.Description)!.Value.RawValue);
    }

    [Fact]
    public async Task Server_FirstFailure_ReturnsWpmErrorAndLeavesLaterPropertyUnwritten()
    {
        var (database, handler, sender, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(objectId, "AV-1");

        var request = new BacnetConfirmedServiceRequest.WritePropertyMultiple(new[]
        {
            new WriteAccessSpecification(objectId, new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
                    BacnetValue.FromString("Kept")),
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.FileSize),
                    BacnetValue.FromUnsigned(1))
            })
        });

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        var wpmError = GetWpmError(sender.LastSentPayload!);
        Assert.Equal(BacnetErrorCode.UnknownProperty, wpmError.Error.ErrorCode);
        Assert.Equal(objectId, wpmError.FirstFailedWriteAttempt.ObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.FileSize, wpmError.FirstFailedWriteAttempt.PropertyIdentifier);
        Assert.Equal("Kept", database.GetObject(objectId)!.GetPropertyValue(BacnetPropertyIdentifier.Description)!.Value.RawValue);
    }

    [Fact]
    public async Task Server_UnknownObject_ReturnsWpmError()
    {
        var (_, handler, sender, _) = CreateServer();
        var missing = new BacnetObjectId(BacnetObjectType.AnalogInput, 99);
        var request = new BacnetConfirmedServiceRequest.WritePropertyMultiple(new[]
        {
            new WriteAccessSpecification(missing, new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
                    BacnetValue.FromString("Nope"))
            })
        });

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        var wpmError = GetWpmError(sender.LastSentPayload!);
        Assert.Equal(BacnetErrorCode.UnknownObject, wpmError.Error.ErrorCode);
        Assert.Equal(missing, wpmError.FirstFailedWriteAttempt.ObjectIdentifier);
    }

    [Fact]
    public async Task Server_WithoutCapability_RejectsUnrecognizedService()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(new DeviceObject(deviceId, database, Array.Empty<IDeviceServiceCapability>()));
        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, deviceId);
        var sender = new MockSender();
        handler.RegisterSender(sender);

        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(objectId, "AV-1");
        await SendConfirmedAsync(handler, sender, TwoPropertyWrite(objectId, "X", "Y"));

        Assert.Equal(BacnetPduType.Reject, GetPduType(sender.LastSentPayload));
    }

    [Fact]
    public async Task Client_WritePropertyMultiple_AgainstInProcessServer()
    {
        var (database, server, _, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 7);
        database.AddOrUpdateObject(objectId, "AV-7");

        var serverAddress = new BacnetAddress(0, new byte[] { 192, 168, 1, 10 });
        var clientAddress = new BacnetAddress(0, new byte[] { 192, 168, 1, 20 });
        var loopback = new LoopbackSender(serverAddress, clientAddress);
        server.RegisterSender(loopback);

        var client = new ClientTransactionHandler(
            NullLogger<ClientTransactionHandler>.Instance,
            loopback,
            new BacnetDriverConfig { TimeoutMs = 2000 });
        loopback.Server = server;
        loopback.Client = client;

        var device = new BacnetDevice(100, serverAddress);
        Assert.True(await client.WritePropertyMultipleAsync(device, new[]
        {
            new WriteAccessSpecification(objectId, new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                    BacnetValue.FromString("From Client")),
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
                    BacnetValue.FromString("Client WPM"))
            })
        }));

        Assert.Equal("From Client", database.GetObject(objectId)!.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)!.Value.RawValue);
        Assert.Equal("Client WPM", database.GetObject(objectId)!.GetPropertyValue(BacnetPropertyIdentifier.Description)!.Value.RawValue);
    }

    private static BacnetConfirmedServiceRequest.WritePropertyMultiple TwoPropertyWrite(
        BacnetObjectId objectId,
        string name,
        string description) =>
        new(new[]
        {
            new WriteAccessSpecification(objectId, new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                    BacnetValue.FromString(name)),
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.Description),
                    BacnetValue.FromString(description))
            })
        });

    private static (BacnetObjectDatabase Database, DeviceDatabaseHandler Handler, MockSender Sender, BacnetObjectId DeviceId) CreateServer()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(deviceId, "Test Device");
        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, deviceId);
        var sender = new MockSender();
        handler.RegisterSender(sender);
        return (database, handler, sender, deviceId);
    }

    private static async Task SendConfirmedAsync(
        DeviceDatabaseHandler handler,
        MockSender sender,
        BacnetConfirmedServiceRequest request)
    {
        sender.Reset();
        var apdu = BuildConfirmedApdu(request);
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 1, 5 });
        Assert.True(await handler.HandleIncomingMessageAsync(sender, remote, BacnetPduType.ConfirmedRequest, apdu));
    }

    private static byte[] BuildConfirmedApdu(BacnetConfirmedServiceRequest request)
    {
        var body = new byte[2048];
        var writer = new BacnetWriter(body);
        bool encoded = request switch
        {
            BacnetConfirmedServiceRequest.WritePropertyMultiple wpm => WritePropertyMultiple.TryEncode(ref writer, wpm),
            _ => false
        };
        Assert.True(encoded);

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)request.ServiceChoice;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private static BacnetPduType GetPduType(byte[]? payload)
    {
        Assert.NotNull(payload);
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int consumed));
        return (BacnetPduType)(payload[consumed] >> 4);
    }

    private static WritePropertyMultipleError GetWpmError(byte[] payload)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        var apdu = payload.AsSpan(npduLen);
        Assert.True(BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out var choice, out int consumed));
        Assert.Equal(BacnetConfirmedServiceChoice.WritePropertyMultiple, choice);
        var reader = new BacnetReader(apdu.Slice(consumed));
        Assert.True(WritePropertyMultipleErrorCodec.TryDecode(ref reader, out var error));
        return error;
    }

    private sealed class LoopbackSender : IBacnetSender
    {
        public LoopbackSender(BacnetAddress serverAddress, BacnetAddress clientAddress)
        {
            ServerAddress = serverAddress;
            ClientAddress = clientAddress;
        }

        public BacnetAddress ServerAddress { get; }
        public BacnetAddress ClientAddress { get; }
        public DeviceDatabaseHandler? Server { get; set; }
        public ClientTransactionHandler? Client { get; set; }

        public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload)
        {
            if (!BacnetNpduCodec.TryDecode(payload.Span, out _, out int consumed))
                return;

            var apdu = payload.Slice(consumed);
            if (!BacnetApduCodec.TryDecodeHeader(apdu.Span, out var pduType, out _, out _, out _))
                return;

            if (destination.Equals(ServerAddress))
            {
                if (Server != null)
                    await Server.HandleIncomingMessageAsync(this, ClientAddress, pduType, apdu);
            }
            else if (Client != null)
            {
                await Client.HandleIncomingMessageAsync(this, ServerAddress, pduType, apdu);
            }
        }
    }
}
