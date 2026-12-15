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

public class DeviceCommunicationControlTests
{
    [Fact]
    public void Codec_DurationAndPassword_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
            BacnetEnableDisableChoice.Disable,
            timeDuration: 15,
            password: DeviceCommunicationControlBehaviour.RequiredPassword);

        var buffer = new byte[128];
        var writer = new BacnetWriter(buffer);
        Assert.True(DeviceCommunicationControlCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(DeviceCommunicationControlCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(BacnetEnableDisableChoice.Disable, decoded.EnableDisable);
        Assert.Equal((ushort)15, decoded.TimeDuration);
        Assert.Equal(DeviceCommunicationControlBehaviour.RequiredPassword, decoded.Password);
    }

    [Fact]
    public void Codec_OmitsOptionals_RoundTrips()
    {
        var request = new BacnetConfirmedServiceRequest.DeviceCommunicationControl(BacnetEnableDisableChoice.Enable);

        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(DeviceCommunicationControlCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(DeviceCommunicationControlCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(BacnetEnableDisableChoice.Enable, decoded.EnableDisable);
        Assert.Null(decoded.TimeDuration);
        Assert.Null(decoded.Password);
    }

    [Fact]
    public void Behaviour_ZeroDuration_RestoresEnableImmediately()
    {
        var behaviour = new DeviceCommunicationControlBehaviour();
        Assert.True(behaviour.TryApply(
            DeviceCommunicationControlBehaviour.RequiredPassword,
            BacnetEnableDisableChoice.Disable,
            0,
            out _));
        Assert.Equal(BacnetEnableDisableChoice.Enable, behaviour.State);
    }

    [Fact]
    public async Task Server_Disable_DropsReadProperty()
    {
        var (database, handler, sender, deviceId) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Disable,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));
        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.ReadProperty(deviceId, BacnetPropertyIdentifier.ObjectName));
        Assert.Null(sender.LastSentPayload);
        Assert.Equal(
            BacnetEnableDisableChoice.Disable,
            ((DeviceObject)database.GetObject(deviceId)!).GetCapability<DeviceCommunicationControlBehaviour>()!.State);
    }

    [Fact]
    public async Task Server_EnableWhileDisabled_RestoresReadProperty()
    {
        var (_, handler, sender, deviceId) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Disable,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Enable,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));
        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.ReadProperty(deviceId, BacnetPropertyIdentifier.ObjectName));
        Assert.Equal(BacnetPduType.ComplexAck, GetPduType(sender.LastSentPayload));
    }

    [Fact]
    public async Task Server_WrongOrMissingPassword_ReturnsPasswordFailure()
    {
        var (_, handler, sender, _) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(BacnetEnableDisableChoice.Disable));
        Assert.Equal(BacnetErrorCode.PasswordFailure, GetErrorCode(sender.LastSentPayload!));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Disable,
                password: "wrong"));
        Assert.Equal(BacnetErrorCode.PasswordFailure, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_WrongPasswordWhileDisabled_StillReturnsPasswordFailure()
    {
        var (_, handler, sender, _) = CreateServer();

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Disable,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));

        sender.Reset();
        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Enable,
                password: "nope"));
        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        Assert.Equal(BacnetErrorCode.PasswordFailure, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_DisableInitiation_RepliesIAmButNotIHave()
    {
        var (database, handler, sender, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(objectId, "AI-1");

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.DisableInitiation,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));

        sender.Reset();
        await SendUnconfirmedAsync(handler, sender, new BacnetUnconfirmedServiceRequest.WhoIs());
        Assert.True(BacnetMessageBuilder.TryDecodeIAm(SkipNpdu(sender.LastSentPayload), out var iAm));
        Assert.NotNull(iAm);

        sender.Reset();
        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoHas(
                BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromIdentifier(objectId)));
        Assert.Null(sender.LastSentPayload);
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
            new BacnetConfirmedServiceRequest.DeviceCommunicationControl(
                BacnetEnableDisableChoice.Disable,
                password: DeviceCommunicationControlBehaviour.RequiredPassword));

        Assert.Equal(BacnetPduType.Reject, GetPduType(sender.LastSentPayload));
    }

    [Fact]
    public async Task Client_DeviceCommunicationControl_AgainstInProcessServer()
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
        Assert.True(await client.DeviceCommunicationControlAsync(
            device,
            BacnetEnableDisableChoice.Disable,
            password: DeviceCommunicationControlBehaviour.RequiredPassword));

        Assert.Equal(
            BacnetEnableDisableChoice.Disable,
            ((DeviceObject)database.GetObject(deviceId)!).GetCapability<DeviceCommunicationControlBehaviour>()!.State);

        Assert.True(await client.DeviceCommunicationControlAsync(
            device,
            BacnetEnableDisableChoice.Enable,
            password: DeviceCommunicationControlBehaviour.RequiredPassword));
        Assert.Equal(
            BacnetEnableDisableChoice.Enable,
            ((DeviceObject)database.GetObject(deviceId)!).GetCapability<DeviceCommunicationControlBehaviour>()!.State);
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
            BacnetConfirmedServiceRequest.DeviceCommunicationControl dcc =>
                DeviceCommunicationControlCodec.TryEncode(ref writer, dcc),
            BacnetConfirmedServiceRequest.ReadProperty read =>
                ReadProperty.TryEncode(ref writer, read),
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
            BacnetUnconfirmedServiceRequest.WhoIs whoIs => WhoIs.TryEncode(ref writer, whoIs),
            BacnetUnconfirmedServiceRequest.WhoHas whoHas => WhoHas.TryEncode(ref writer, whoHas),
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

    private static BacnetErrorCode GetErrorCode(byte[] payload)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        var apdu = payload.AsSpan(npduLen);
        Assert.True(BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out _, out int consumed));
        var reader = new BacnetReader(apdu.Slice(consumed));
        Assert.True(BacnetErrorCodec.TryDecode(ref reader, out var error));
        return error.ErrorCode;
    }

    private static ReadOnlyMemory<byte> SkipNpdu(byte[]? payload)
    {
        Assert.NotNull(payload);
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        return payload.AsMemory(npduLen);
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
