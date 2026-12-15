using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.Properties;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class CreateDeleteObjectTests
{
    [Fact]
    public void CreateObjectCodec_TypeSpecifier_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.AnalogInput));

        AssertRoundTrip(request, decoded =>
        {
            Assert.True(decoded.Specifier.IsType);
            Assert.Equal(BacnetObjectType.AnalogInput, decoded.Specifier.ObjectType);
            Assert.Equal(0, decoded.ListOfInitialValues.Length);
        });
    }

    [Fact]
    public void CreateObjectCodec_IdentifierAndInitialValues_RoundTrips()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 12);
        var initials = new[]
        {
            new BacnetPropertyValue(
                new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                BacnetValue.FromString("Room Temp"))
        };
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(objectId),
            initials);

        AssertRoundTrip(request, decoded =>
        {
            Assert.False(decoded.Specifier.IsType);
            Assert.Equal(objectId, decoded.Specifier.ObjectIdentifier);
            Assert.Equal(1, decoded.ListOfInitialValues.Length);
            Assert.Equal(BacnetPropertyIdentifier.ObjectName, decoded.ListOfInitialValues.Span[0].PropertyIdentifier);
            Assert.Equal("Room Temp", decoded.ListOfInitialValues.Span[0].Values.Span[0].RawValue);
        });
    }

    [Fact]
    public void CreateObjectAck_RoundTrips()
    {
        var ack = new BacnetConfirmedServiceAck.CreateObject(new BacnetObjectId(BacnetObjectType.BinaryInput, 3));
        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(CreateObjectAck.TryEncode(ref writer, ack));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(CreateObjectAck.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(ack.ObjectIdentifier, decoded.ObjectIdentifier);
    }

    [Fact]
    public void DeleteObjectCodec_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.DeleteObject(new BacnetObjectId(BacnetObjectType.AnalogOutput, 7));
        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(DeleteObjectCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(DeleteObjectCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(request.ObjectIdentifier, decoded.ObjectIdentifier);
    }

    [Fact]
    public async Task Server_CreateObjectByIdentifier_AddsObjectAndIncrementsDatabaseRevision()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        var device = (DeviceObject)database.GetObject(deviceId)!;
        var revisionBefore = device.GetProperty<DatabaseRevisionProperty>().Value;

        var createdId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(createdId),
            new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                    BacnetValue.FromString("AI-5"))
            });

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.ComplexAck, GetPduType(sender.LastSentPayload));
        Assert.NotNull(database.GetObject(createdId));
        Assert.Equal("AI-5", database.GetObject(createdId)!.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)!.Value.RawValue);
        var objectList = (BacnetObjectId[])device.GetPropertyValue(BacnetPropertyIdentifier.ObjectList)!.Value.RawValue!;
        Assert.Contains(createdId, objectList);
        Assert.True(device.GetProperty<DatabaseRevisionProperty>().Value > revisionBefore);
    }

    [Fact]
    public async Task Server_CreateObjectByType_AllocatesLowestUnusedInstance()
    {
        var (database, handler, sender, _) = CreateServer();
        database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.AnalogInput, 0), "AI-0");

        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.AnalogInput));

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.ComplexAck, GetPduType(sender.LastSentPayload));
        Assert.NotNull(database.GetObject(new BacnetObjectId(BacnetObjectType.AnalogInput, 1)));
    }

    [Fact]
    public async Task Server_CreateObject_DuplicateId_ReturnsObjectIdentifierAlreadyExists()
    {
        var (database, handler, sender, _) = CreateServer();
        var existing = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        database.AddOrUpdateObject(existing, "Existing");

        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(existing));

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        Assert.Equal(BacnetErrorCode.ObjectIdentifierAlreadyExists, GetErrorCode(sender.LastSentPayload!));
    }

    [Theory]
    [MemberData(nameof(PrimitiveCatalogTypes))]
    public async Task Server_CreateObject_PrimitiveValueTypes_Succeed(BacnetObjectType type)
    {
        var (database, handler, sender, _) = CreateServer();
        var createdId = new BacnetObjectId(type, 1);
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(createdId));

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.ComplexAck, GetPduType(sender.LastSentPayload));
        Assert.NotNull(database.GetObject(createdId));
        Assert.IsType<PrimitiveValueObject>(database.GetObject(createdId));
    }

    public static IEnumerable<object[]> PrimitiveCatalogTypes() =>
        PrimitiveValueCatalog.All.Select(s => new object[] { s.Type });

    [Fact]
    public async Task Server_CreateObject_Accumulator_Succeeds()
    {
        var (database, handler, sender, _) = CreateServer();
        var createdId = new BacnetObjectId(BacnetObjectType.Accumulator, 1);
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(createdId));

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.ComplexAck, GetPduType(sender.LastSentPayload));
        Assert.IsType<AccumulatorObject>(database.GetObject(createdId));
    }

    [Fact]
    public async Task Server_CreateObject_UnsupportedAndDeviceTypes_Fail()
    {
        var (_, handler, sender, deviceId) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.CreateObject(
                BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.Command)));
        Assert.Equal(BacnetErrorCode.UnsupportedObjectType, GetErrorCode(sender.LastSentPayload!));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.CreateObject(
                BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(deviceId)));
        Assert.Equal(BacnetErrorCode.UnsupportedObjectType, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_CreateObject_InvalidInitialValue_RollsBack()
    {
        var (database, handler, sender, _) = CreateServer();
        var createdId = new BacnetObjectId(BacnetObjectType.AnalogInput, 9);
        var request = new BacnetConfirmedServiceRequest.CreateObject(
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(createdId),
            new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectType),
                    BacnetValue.FromEnumerated((uint)BacnetObjectType.AnalogInput))
            });

        await SendConfirmedAsync(handler, sender, request);

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        Assert.Equal(BacnetErrorCode.WriteAccessDenied, GetErrorCode(sender.LastSentPayload!));
        Assert.Null(database.GetObject(createdId));
    }

    [Fact]
    public async Task Server_DeleteObject_RemovesObject()
    {
        var (database, handler, sender, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.BinaryValue, 2);
        database.AddOrUpdateObject(objectId, "BV-2");

        await SendConfirmedAsync(handler, sender, new BacnetConfirmedServiceRequest.DeleteObject(objectId));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        Assert.Null(database.GetObject(objectId));
    }

    [Fact]
    public async Task Server_DeleteObject_DeviceAndUnknownAndConfigFile_AreRejected()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        database.AddOrUpdateObject(ObjectLifecycleService.ConfigurationFileId, "ConfigurationFile");

        await SendConfirmedAsync(handler, sender, new BacnetConfirmedServiceRequest.DeleteObject(deviceId));
        Assert.Equal(BacnetErrorCode.ObjectDeletionNotPermitted, GetErrorCode(sender.LastSentPayload!));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeleteObject(ObjectLifecycleService.ConfigurationFileId));
        Assert.Equal(BacnetErrorCode.ObjectDeletionNotPermitted, GetErrorCode(sender.LastSentPayload!));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeleteObject(new BacnetObjectId(BacnetObjectType.AnalogInput, 99)));
        Assert.Equal(BacnetErrorCode.UnknownObject, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_CreateObject_WithoutCapability_RejectsUnrecognizedService()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(new DeviceObject(deviceId, database, Array.Empty<IDeviceServiceCapability>()));
        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, deviceId);
        var sender = new MockSender();
        handler.RegisterSender(sender);

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.CreateObject(
                BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.AnalogInput)));

        Assert.Equal(BacnetPduType.Reject, GetPduType(sender.LastSentPayload));
    }

    [Fact]
    public async Task Client_CreateAndDeleteObject_AgainstInProcessServer()
    {
        var (database, server, _, _) = CreateServer();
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
        var created = await client.CreateObjectAsync(
            device,
            BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(
                new BacnetObjectId(BacnetObjectType.AnalogInput, 42)),
            new[]
            {
                new BacnetPropertyValue(
                    new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName),
                    BacnetValue.FromString("Created By Client"))
            });

        Assert.Equal(new BacnetObjectId(BacnetObjectType.AnalogInput, 42), created);
        Assert.NotNull(database.GetObject(created));

        Assert.True(await client.DeleteObjectAsync(device, created));
        Assert.Null(database.GetObject(created));
    }

    private static void AssertRoundTrip(
        BacnetConfirmedServiceRequest.CreateObject request,
        Action<BacnetConfirmedServiceRequest.CreateObject> assert)
    {
        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(CreateObjectCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(CreateObjectCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        assert(decoded);
    }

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
        var handled = await handler.HandleIncomingMessageAsync(sender, remote, BacnetPduType.ConfirmedRequest, apdu);
        Assert.True(handled);
    }

    private static byte[] BuildConfirmedApdu(BacnetConfirmedServiceRequest request)
    {
        var body = new byte[2048];
        var writer = new BacnetWriter(body);
        bool encoded = request switch
        {
            BacnetConfirmedServiceRequest.CreateObject create => CreateObjectCodec.TryEncode(ref writer, create),
            BacnetConfirmedServiceRequest.DeleteObject delete => DeleteObjectCodec.TryEncode(ref writer, delete),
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

    private static BacnetErrorCode GetErrorCode(byte[] payload)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        var apdu = payload.AsSpan(npduLen);
        Assert.True(BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out var service, out int consumed));
        var reader = new BacnetReader(apdu.Slice(consumed));
        Assert.True(BacnetErrorPduBodyCodec.TryDecode(ref reader, service, out var error));
        return error.ErrorCode;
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
            {
                return;
            }

            var apdu = payload.Slice(consumed);
            if (!BacnetApduCodec.TryDecodeHeader(apdu.Span, out var pduType, out _, out _, out _))
            {
                return;
            }

            if (destination.Equals(ServerAddress))
            {
                if (Server != null)
                {
                    await Server.HandleIncomingMessageAsync(this, ClientAddress, pduType, apdu);
                }
            }
            else if (Client != null)
            {
                await Client.HandleIncomingMessageAsync(this, ServerAddress, pduType, apdu);
            }
        }
    }
}
