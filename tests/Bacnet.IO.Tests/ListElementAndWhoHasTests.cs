using System;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class ListElementAndWhoHasTests
{
    [Fact]
    public void AddListElementCodec_DateList_RoundTrips()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        var entry = new BacnetCalendarEntry(new BacnetDate(126, 9, 11, 5));
        var request = new BacnetConfirmedServiceRequest.AddListElement(
            objectId,
            BacnetPropertyIdentifier.DateList,
            new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entry) });

        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(AddListElementCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(AddListElementCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(objectId, decoded.ObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.DateList, decoded.PropertyIdentifier);
        Assert.Equal(1, decoded.ListOfElements.Length);
        Assert.Equal(entry, (BacnetCalendarEntry)decoded.ListOfElements.Span[0].RawValue!);
    }

    [Fact]
    public void RemoveListElementCodec_RecipientList_RoundTrips()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.NotificationClass, 1);
        var destination = SampleDestination(200);
        var request = new BacnetConfirmedServiceRequest.RemoveListElement(
            objectId,
            BacnetPropertyIdentifier.RecipientList,
            new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, destination) });

        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(RemoveListElementCodec.TryEncode(ref writer, request));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(RemoveListElementCodec.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(destination, (BacnetDestination)decoded.ListOfElements.Span[0].RawValue!);
    }

    [Fact]
    public async Task Server_AddAndRemove_CalendarDateList()
    {
        var (database, handler, sender, _) = CreateServer();
        var calendarId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        database.AddOrUpdateObject(calendarId, "Cal-1");
        var entry = new BacnetCalendarEntry(new BacnetDate(126, 3, 15, 7));

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.AddListElement(
                calendarId,
                BacnetPropertyIdentifier.DateList,
                new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entry) }));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        var afterAdd = (BacnetCalendarEntry[])database.GetObject(calendarId)!.GetPropertyValue(BacnetPropertyIdentifier.DateList)!.Value.RawValue!;
        Assert.Contains(entry, afterAdd);

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.RemoveListElement(
                calendarId,
                BacnetPropertyIdentifier.DateList,
                new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entry) }));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        var afterRemove = (BacnetCalendarEntry[])database.GetObject(calendarId)!.GetPropertyValue(BacnetPropertyIdentifier.DateList)!.Value.RawValue!;
        Assert.Empty(afterRemove);
    }

    [Fact]
    public async Task Server_AddAndRemove_NotificationClassRecipientList()
    {
        var (database, handler, sender, _) = CreateServer();
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, 1);
        database.AddOrUpdateObject(ncId, "NC-1");
        var destination = SampleDestination(55);
        var second = SampleDestination(56);

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.AddListElement(
                ncId,
                BacnetPropertyIdentifier.RecipientList,
                new[]
                {
                    new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, destination),
                    new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, second)
                }));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        var afterAdd = (BacnetDestination[])database.GetObject(ncId)!.GetPropertyValue(BacnetPropertyIdentifier.RecipientList)!.Value.RawValue!;
        Assert.Contains(destination, afterAdd);
        Assert.Contains(second, afterAdd);

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.RemoveListElement(
                ncId,
                BacnetPropertyIdentifier.RecipientList,
                new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, destination) }));

        Assert.Equal(BacnetPduType.SimpleAck, GetPduType(sender.LastSentPayload));
        var afterRemove = (BacnetDestination[])database.GetObject(ncId)!.GetPropertyValue(BacnetPropertyIdentifier.RecipientList)!.Value.RawValue!;
        Assert.DoesNotContain(destination, afterRemove);
        Assert.Contains(second, afterRemove);
    }

    [Fact]
    public async Task Server_RemoveMissing_ReturnsListElementNotFound()
    {
        var (database, handler, sender, _) = CreateServer();
        var calendarId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        database.AddOrUpdateObject(calendarId, "Cal-1");
        var missing = new BacnetCalendarEntry(new BacnetDate(126, 1, 1, 4));

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.RemoveListElement(
                calendarId,
                BacnetPropertyIdentifier.DateList,
                new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, missing) }));

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        Assert.Equal(BacnetErrorCode.ListElementNotFound, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_WeeklySchedule_ReturnsPropertyIsNotAList()
    {
        var (database, handler, sender, _) = CreateServer();
        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, 1);
        database.AddOrUpdateObject(scheduleId, "Sched-1");

        await SendConfirmedAsync(
            handler,
            sender,
            new BacnetConfirmedServiceRequest.AddListElement(
                scheduleId,
                BacnetPropertyIdentifier.WeeklySchedule,
                new[] { new BacnetValue(BacnetApplicationTags.Null, null) }));

        Assert.Equal(BacnetPduType.Error, GetPduType(sender.LastSentPayload));
        Assert.Equal(BacnetErrorCode.PropertyIsNotAList, GetErrorCode(sender.LastSentPayload!));
    }

    [Fact]
    public async Task Server_WhoHasById_RepliesIHave()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
        database.AddOrUpdateObject(objectId, "AI-5");

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoHas(
                BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromIdentifier(objectId)));

        var iHave = DecodeIHave(sender.LastSentPayload);
        Assert.Equal(deviceId, iHave.DeviceIdentifier);
        Assert.Equal(objectId, iHave.ObjectIdentifier);
        Assert.Equal("AI-5", iHave.ObjectName);
    }

    [Fact]
    public async Task Server_WhoHasByName_RepliesIHave()
    {
        var (database, handler, sender, deviceId) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogValue, 3);
        database.AddOrUpdateObject(objectId, "Room Temp");

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoHas(
                BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromName("Room Temp")));

        var iHave = DecodeIHave(sender.LastSentPayload);
        Assert.Equal(deviceId, iHave.DeviceIdentifier);
        Assert.Equal(objectId, iHave.ObjectIdentifier);
        Assert.Equal("Room Temp", iHave.ObjectName);
    }

    [Fact]
    public async Task Server_WhoHasOutOfRange_DoesNotReply()
    {
        var (database, handler, sender, _) = CreateServer();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(objectId, "AI-1");

        await SendUnconfirmedAsync(
            handler,
            sender,
            new BacnetUnconfirmedServiceRequest.WhoHas(
                BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromIdentifier(objectId),
                new BacnetUnconfirmedServiceRequest.WhoHas.Limits(1, 10)));

        Assert.Null(sender.LastSentPayload);
    }

    [Fact]
    public async Task Client_AddListElement_AgainstInProcessServer()
    {
        var (database, server, _, _) = CreateServer();
        var calendarId = new BacnetObjectId(BacnetObjectType.Calendar, 2);
        database.AddOrUpdateObject(calendarId, "Cal-2");
        var entry = new BacnetCalendarEntry(new BacnetDate(126, 6, 1, 1));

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
        Assert.True(await client.AddListElementAsync(
            device,
            calendarId,
            BacnetPropertyIdentifier.DateList,
            new[] { new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entry) }));

        var list = (BacnetCalendarEntry[])database.GetObject(calendarId)!.GetPropertyValue(BacnetPropertyIdentifier.DateList)!.Value.RawValue!;
        Assert.Contains(entry, list);
    }

    private static BacnetDestination SampleDestination(uint deviceInstance) =>
        new(
            BacnetBitString.FromBits(new[] { true, true, true, true, true, false, false }),
            new BacnetTime(8, 0, 0, 0),
            new BacnetTime(18, 0, 0, 0),
            new BacnetRecipient(new BacnetObjectId(BacnetObjectType.Device, deviceInstance)),
            1u,
            true,
            BacnetBitString.FromBits(new[] { true, true, true }));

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

    private static async Task SendUnconfirmedAsync(
        DeviceDatabaseHandler handler,
        MockSender sender,
        BacnetUnconfirmedServiceRequest request)
    {
        sender.Reset();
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
            BacnetConfirmedServiceRequest.AddListElement add => AddListElementCodec.TryEncode(ref writer, add),
            BacnetConfirmedServiceRequest.RemoveListElement remove => RemoveListElementCodec.TryEncode(ref writer, remove),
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
        Assert.True(BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out var service, out int consumed));
        var reader = new BacnetReader(apdu.Slice(consumed));
        Assert.True(BacnetErrorPduBodyCodec.TryDecode(ref reader, service, out var error));
        return error.ErrorCode;
    }

    private static BacnetUnconfirmedServiceRequest.IHave DecodeIHave(byte[]? payload)
    {
        Assert.NotNull(payload);
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        var apdu = payload.AsMemory(npduLen);
        Assert.True(BacnetMessageBuilder.TryDecodeIHave(apdu, out var iHave));
        Assert.NotNull(iHave);
        return iHave;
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
