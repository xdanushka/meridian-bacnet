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

public class TextMessageTests
{
    private static readonly BacnetObjectId SourceDevice = new(BacnetObjectType.Device, 200);

    [Fact]
    public void Codec_Confirmed_OmitsClass_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Normal,
            "hello");

        var decoded = RoundTripConfirmed(request);
        Assert.Equal(SourceDevice, decoded.TextMessageSourceDevice);
        Assert.Equal(BacnetMessagePriority.Normal, decoded.MessagePriority);
        Assert.Equal("hello", decoded.Message);
        Assert.False(decoded.MessageClass.HasValue);
    }

    [Fact]
    public void Codec_Confirmed_NumericClass_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Urgent,
            "alarm",
            BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromNumeric(7));

        var decoded = RoundTripConfirmed(request);
        Assert.Equal(BacnetMessagePriority.Urgent, decoded.MessagePriority);
        Assert.True(decoded.MessageClass.HasValue);
        Assert.True(decoded.MessageClass!.Value.IsNumeric);
        Assert.Equal(7u, decoded.MessageClass.Value.Numeric);
    }

    [Fact]
    public void Codec_Confirmed_CharacterClass_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Normal,
            "note",
            BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromCharacter("ops"));

        var decoded = RoundTripConfirmed(request);
        Assert.True(decoded.MessageClass.HasValue);
        Assert.False(decoded.MessageClass!.Value.IsNumeric);
        Assert.Equal("ops", decoded.MessageClass.Value.Character);
    }

    [Fact]
    public void Codec_Unconfirmed_OmitsClass_RoundTrips()
    {
        var request = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Normal,
            "hello");

        var decoded = RoundTripUnconfirmed(request);
        Assert.Equal(SourceDevice, decoded.TextMessageSourceDevice);
        Assert.Equal("hello", decoded.Message);
        Assert.False(decoded.MessageClass.HasValue);
    }

    [Fact]
    public void Codec_Unconfirmed_NumericAndCharacterClass_RoundTrips()
    {
        var numeric = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Urgent,
            "n",
            BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice.FromNumeric(3));
        var numericDecoded = RoundTripUnconfirmed(numeric);
        Assert.True(numericDecoded.MessageClass!.Value.IsNumeric);
        Assert.Equal(3u, numericDecoded.MessageClass.Value.Numeric);

        var character = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
            SourceDevice,
            BacnetMessagePriority.Normal,
            "c",
            BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice.FromCharacter("lab"));
        var characterDecoded = RoundTripUnconfirmed(character);
        Assert.False(characterDecoded.MessageClass!.Value.IsNumeric);
        Assert.Equal("lab", characterDecoded.MessageClass.Value.Character);
    }

    [Fact]
    public async Task Server_Confirmed_SimpleAckAndRecordsMessage()
    {
        var (database, handler, sender, deviceId) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
                SourceDevice,
                BacnetMessagePriority.Urgent,
                "plant alarm",
                BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromNumeric(1)));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        var last = LastReceived(database, deviceId);
        Assert.NotNull(last);
        Assert.True(last.Value.Confirmed);
        Assert.Equal(SourceDevice, last.Value.SourceDevice);
        Assert.Equal(BacnetMessagePriority.Urgent, last.Value.Priority);
        Assert.Equal("plant alarm", last.Value.Message);
        Assert.True(last.Value.ClassIsNumeric);
        Assert.Equal(1u, last.Value.ClassNumeric);
    }

    [Fact]
    public async Task Server_Unconfirmed_NoPduAndRecordsMessage()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        sender.Reset();

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
                SourceDevice,
                BacnetMessagePriority.Normal,
                "status ok"));

        Assert.Null(sender.LastSentPayload);
        var last = LastReceived(database, deviceId);
        Assert.NotNull(last);
        Assert.False(last.Value.Confirmed);
        Assert.Equal("status ok", last.Value.Message);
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

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
                SourceDevice,
                BacnetMessagePriority.Normal,
                "ignored"));

        Assert.Equal(BacnetPduType.Reject, GetPduType(sender.LastSentPayload));
    }

    [Fact]
    public async Task Client_ConfirmedTextMessage_AgainstInProcessServer()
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

        var device = new BacnetDevice(100, serverAddress);
        Assert.True(await client.ConfirmedTextMessageAsync(
            device,
            SourceDevice,
            "from client",
            BacnetMessagePriority.Normal,
            BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromCharacter("ops")));

        var last = LastReceived(database, deviceId);
        Assert.NotNull(last);
        Assert.True(last.Value.Confirmed);
        Assert.Equal("from client", last.Value.Message);
        Assert.False(last.Value.ClassIsNumeric);
        Assert.Equal("ops", last.Value.ClassCharacter);
    }

    private static BacnetConfirmedServiceRequest.ConfirmedTextMessage RoundTripConfirmed(
        BacnetConfirmedServiceRequest.ConfirmedTextMessage request)
    {
        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(TextMessageCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(TextMessageCodec.TryDecodeConfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        return decoded;
    }

    private static BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage RoundTripUnconfirmed(
        BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage request)
    {
        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(TextMessageCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(TextMessageCodec.TryDecodeUnconfirmed(ref reader, out var decoded));
        Assert.NotNull(decoded);
        return decoded;
    }

    private static TextMessageBehaviour.ReceivedTextMessage? LastReceived(BacnetObjectDatabase database, BacnetObjectId deviceId)
    {
        return ((DeviceObject)database.GetObject(deviceId)!).GetCapability<TextMessageBehaviour>()!.LastReceived;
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
        var apdu = BuildConfirmedApdu(request);
        var remote = new BacnetAddress(0, new byte[] { 192, 168, 1, 5 });
        Assert.True(await handler.HandleIncomingMessageAsync(sender, remote, BacnetPduType.ConfirmedRequest, apdu));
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

    private static byte[] BuildConfirmedApdu(BacnetConfirmedServiceRequest request)
    {
        var body = new byte[2048];
        var writer = new BacnetWriter(body);
        bool encoded = request switch
        {
            BacnetConfirmedServiceRequest.ConfirmedTextMessage text =>
                TextMessageCodec.TryEncode(ref writer, text),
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

    private static byte[] BuildUnconfirmedApdu(BacnetUnconfirmedServiceRequest request)
    {
        var body = new byte[256];
        var writer = new BacnetWriter(body);
        bool encoded = request switch
        {
            BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage text =>
                TextMessageCodec.TryEncode(ref writer, text),
            _ => false
        };
        Assert.True(encoded);

        var apdu = new byte[2 + writer.WrittenBytes];
        apdu[0] = (byte)((byte)BacnetPduType.UnconfirmedRequest << 4);
        apdu[1] = (byte)request.ServiceChoice;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(2));
        return apdu;
    }

    private static BacnetPduType GetPduType(byte[]? payload)
    {
        Assert.NotNull(payload);
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int consumed));
        return (BacnetPduType)(payload[consumed] >> 4);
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
