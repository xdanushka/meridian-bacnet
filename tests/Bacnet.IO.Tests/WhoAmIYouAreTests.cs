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

public class WhoAmIYouAreTests
{
    [Fact]
    public void Codec_WhoAmI_RoundTrips()
    {
        var request = new BacnetUnconfirmedServiceRequest.WhoAmI(999, "Meridian-Node-01", "SN-100");
        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(WhoAmI.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(WhoAmI.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal((ushort)999, decoded.VendorId);
        Assert.Equal("Meridian-Node-01", decoded.ModelName);
        Assert.Equal("SN-100", decoded.SerialNumber);
    }

    [Fact]
    public void Codec_YouAre_OmitsOptionals_RoundTrips()
    {
        var request = new BacnetUnconfirmedServiceRequest.YouAre(999, "Meridian-Node-01", "SN-100");
        var decoded = RoundTripYouAre(request);
        Assert.Equal((ushort)999, decoded.VendorId);
        Assert.Equal("Meridian-Node-01", decoded.ModelName);
        Assert.Equal("SN-100", decoded.SerialNumber);
        Assert.False(decoded.DeviceIdentifier.HasValue);
        Assert.False(decoded.DeviceMacAddress.HasValue);
    }

    [Fact]
    public void Codec_YouAre_DeviceIdAndMac_RoundTrips()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 42);
        var mac = new byte[] { 0xC0, 0xA8, 0x01, 0x0A, 0xBA, 0xC0 };
        var request = new BacnetUnconfirmedServiceRequest.YouAre(
            999,
            "Meridian-Node-01",
            "SN-100",
            deviceId,
            mac);

        var decoded = RoundTripYouAre(request);
        Assert.Equal(deviceId, decoded.DeviceIdentifier);
        Assert.True(decoded.DeviceMacAddress.HasValue);
        Assert.Equal(mac, decoded.DeviceMacAddress.Value.ToArray());
    }

    [Fact]
    public async Task Server_WhoAmI_SendsYouAreAndRecords()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        sender.Reset();

        var who = new BacnetUnconfirmedServiceRequest.WhoAmI(12, "Other", "ABC");
        await SendUnconfirmedAsync(handler, sender, who);

        var last = GetBehaviour(database, deviceId).LastWhoAmI;
        Assert.NotNull(last);
        Assert.Equal((ushort)12, last.VendorId);
        Assert.Equal("Other", last.ModelName);
        Assert.Equal("ABC", last.SerialNumber);

        var youAre = DecodeYouAre(sender.LastSentPayload);
        Assert.Equal((ushort)12, youAre.VendorId);
        Assert.Equal("Other", youAre.ModelName);
        Assert.Equal("ABC", youAre.SerialNumber);
        Assert.Equal(new BacnetObjectId(BacnetObjectType.Device, deviceId.Instance + 1), youAre.DeviceIdentifier);
        Assert.Equal(deviceId.Instance + 1, GetBehaviour(database, deviceId).LastAssignedInstance);
    }

    [Fact]
    public async Task Server_WhoAmI_SameIdentity_ReusesAssignedInstance()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        var who = new BacnetUnconfirmedServiceRequest.WhoAmI(12, "Other", "ABC");

        await SendUnconfirmedAsync(handler, sender, who);
        var first = DecodeYouAre(sender.LastSentPayload);
        sender.Reset();
        await SendUnconfirmedAsync(handler, sender, who);
        var second = DecodeYouAre(sender.LastSentPayload);

        Assert.Equal(first.DeviceIdentifier, second.DeviceIdentifier);
        Assert.Equal(new BacnetObjectId(BacnetObjectType.Device, deviceId.Instance + 1), first.DeviceIdentifier);

        sender.Reset();
        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoAmI(12, "Other", "DEF"));
        var other = DecodeYouAre(sender.LastSentPayload);
        Assert.Equal(new BacnetObjectId(BacnetObjectType.Device, deviceId.Instance + 2), other.DeviceIdentifier);
    }

    [Fact]
    public async Task Server_WhoAmI_DccDisable_NoPdu()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        var dcc = ((DeviceObject)database.GetObject(deviceId)!).GetCapability<DeviceCommunicationControlBehaviour>()!;
        Assert.True(dcc.TryApply(
            DeviceCommunicationControlBehaviour.RequiredPassword,
            BacnetEnableDisableChoice.Disable,
            null,
            out _));
        sender.Reset();

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoAmI(12, "Other", "ABC"));

        Assert.Null(sender.LastSentPayload);
        Assert.Null(GetBehaviour(database, deviceId).LastWhoAmI);
    }

    [Fact]
    public async Task Server_YouAre_NoPduRecordsAndLeavesInstanceUnchanged()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        sender.Reset();

        var assigned = new BacnetObjectId(BacnetObjectType.Device, 42);
        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.YouAre(
                12,
                "Other",
                "NOPE",
                assigned,
                new byte[] { 1, 2, 3 }));

        Assert.Null(sender.LastSentPayload);
        var last = GetBehaviour(database, deviceId).LastYouAre;
        Assert.NotNull(last);
        Assert.Equal(assigned, last.DeviceIdentifier);
        Assert.Equal(deviceId, database.GetObject(deviceId)!.ObjectId);
        Assert.Null(GetBehaviour(database, deviceId).AppliedDeviceIdentifier);
    }

    [Fact]
    public async Task Server_YouAre_MatchingIdentity_AppliesDeviceInstance()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        sender.Reset();

        var assigned = new BacnetObjectId(BacnetObjectType.Device, 42);
        var mac = new byte[] { 0x0A, 0x0B, 0x0C };
        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.YouAre(
                999,
                "Meridian-Node-01",
                "SN-100",
                assigned,
                mac));

        Assert.Null(sender.LastSentPayload);
        Assert.Null(database.GetObject(deviceId));
        var moved = database.GetObject(assigned);
        Assert.NotNull(moved);
        Assert.Equal(assigned, moved.ObjectId);
        var behaviour = ((DeviceObject)moved).GetCapability<WhoAmIBehaviour>()!;
        Assert.Equal(assigned, behaviour.AppliedDeviceIdentifier);
        Assert.Equal(mac, behaviour.AppliedMac!.Value.ToArray());
    }

    [Fact]
    public async Task Server_WithoutCapability_IgnoresWhoAmIAndYouAre()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var device = new DeviceObject(deviceId, database, Array.Empty<IDeviceServiceCapability>());
        database.AddOrUpdateObject(device);
        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, deviceId);
        var sender = new MockSender();
        handler.RegisterSender(sender);

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoAmI(1, "x", "y"));
        Assert.Null(sender.LastSentPayload);
        Assert.Null(device.GetCapability<WhoAmIBehaviour>());

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.YouAre(1, "x", "y"));
        Assert.Null(sender.LastSentPayload);
    }

    [Fact]
    public async Task Client_WhoAmIAndYouAre_AgainstInProcessServer()
    {
        var (database, server, _, deviceId) = CreateServer();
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

        await client.WhoAmIAsync(77, "ClientModel", "SN-CLIENT");
        var who = GetBehaviour(database, deviceId).LastWhoAmI;
        Assert.NotNull(who);
        Assert.Equal((ushort)77, who.VendorId);
        Assert.Equal("ClientModel", who.ModelName);
        Assert.Equal("SN-CLIENT", who.SerialNumber);

        var device = new BacnetDevice(100, serverAddress);
        var assigned = new BacnetObjectId(BacnetObjectType.Device, 55);
        await client.YouAreAsync(device, 999, "Meridian-Node-01", "SN-100", assigned);
        var you = GetBehaviour(database, assigned).LastYouAre;
        Assert.NotNull(you);
        Assert.Equal(assigned, you.DeviceIdentifier);
        Assert.Equal(assigned, database.GetObject(assigned)!.ObjectId);
        Assert.Null(database.GetObject(deviceId));
    }

    private static BacnetUnconfirmedServiceRequest.YouAre RoundTripYouAre(
        BacnetUnconfirmedServiceRequest.YouAre request)
    {
        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(YouAre.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(YouAre.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        return decoded;
    }

    private static BacnetUnconfirmedServiceRequest.YouAre DecodeYouAre(byte[]? payload)
    {
        Assert.NotNull(payload);
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        Assert.True(BacnetMessageBuilder.TryDecodeYouAre(payload.AsMemory(npduLen), out var youAre));
        Assert.NotNull(youAre);
        return youAre;
    }

    private static WhoAmIBehaviour GetBehaviour(BacnetObjectDatabase database, BacnetObjectId deviceId)
    {
        return ((DeviceObject)database.GetObject(deviceId)!).GetCapability<WhoAmIBehaviour>()!;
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

    private static async Task SendUnconfirmedAsync(
        DeviceDatabaseHandler handler,
        MockSender sender,
        BacnetUnconfirmedServiceRequest request)
    {
        var apdu = BuildUnconfirmedApdu(request);
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 1, 5 });
        Assert.True(await handler.HandleIncomingMessageAsync(sender, remote, BacnetPduType.UnconfirmedRequest, apdu));
    }

    private static byte[] BuildUnconfirmedApdu(BacnetUnconfirmedServiceRequest request)
    {
        var body = new byte[256];
        var writer = new BacnetWriter(body);
        bool encoded = request switch
        {
            BacnetUnconfirmedServiceRequest.WhoAmI whoAmI => WhoAmI.TryEncode(ref writer, whoAmI),
            BacnetUnconfirmedServiceRequest.YouAre youAre => YouAre.TryEncode(ref writer, youAre),
            _ => false
        };
        Assert.True(encoded);

        var apdu = new byte[2 + writer.WrittenBytes];
        apdu[0] = (byte)((byte)BacnetPduType.UnconfirmedRequest << 4);
        apdu[1] = (byte)request.ServiceChoice;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(2));
        return apdu;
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

            if (destination.Equals(ServerAddress) || destination.IsMacBroadcast)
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
