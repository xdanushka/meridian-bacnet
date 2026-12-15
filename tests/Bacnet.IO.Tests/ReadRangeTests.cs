using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.Trend;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class ReadRangeTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly BacnetObjectId _deviceId;
    private readonly DeviceDatabaseHandler _handler;
    private readonly CaptureSender _capture;

    public ReadRangeTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        _deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(_deviceId, "Test Device");
        _capture = new CaptureSender();
        _handler = new DeviceDatabaseHandler(
            NullLogger<DeviceDatabaseHandler>.Instance,
            _database,
            _deviceId);
        _handler.RegisterSender(_capture);
    }

    [Fact]
    public void ProtocolServicesSupported_AdvertisesReadRange()
    {
        var device = (DeviceObject)_database.GetObject(_deviceId)!;
        var raw = device.GetProperty<ProtocolServicesSupportedProperty>()!.GetValue().RawValue;
        Assert.IsType<BacnetBitString>(raw);
        var flags = ((BacnetBitString)raw).ToFlags<BacnetServicesSupported>();
        Assert.True(flags.HasFlag(BacnetServicesSupported.ReadRange));
    }

    [Fact]
    public async Task ReadRange_AllRecords_ReturnsLogBufferEntries()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 1f,
            new DateTime(2026, 7, 20, 11, 0, 0), 2f,
            new DateTime(2026, 7, 20, 12, 0, 0), 3f);

        var ack = await SendReadRangeAsync(
            BacnetConfirmedServiceRequest.ReadRange.CreateAllRecords(tl.ObjectId, BacnetPropertyIdentifier.LogBuffer));

        Assert.NotNull(ack);
        Assert.Equal(3u, ack!.ItemCount);
        Assert.Equal(BacnetResultFlags.FirstItem | BacnetResultFlags.LastItem, ack.ResultFlags);
        Assert.Equal(1u, ack.FirstSequenceNumber);
        Assert.Equal(1f, GetRecordValue(ack, 0));
        Assert.Equal(3f, GetRecordValue(ack, 2));
    }

    [Fact]
    public async Task ReadRange_ByPosition_ReturnsRequestedSlice()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 1f,
            new DateTime(2026, 7, 20, 11, 0, 0), 2f,
            new DateTime(2026, 7, 20, 12, 0, 0), 3f);

        var ack = await SendReadRangeAsync(
            BacnetConfirmedServiceRequest.ReadRange.CreateByPosition(tl.ObjectId, BacnetPropertyIdentifier.LogBuffer, 2, 2));

        Assert.NotNull(ack);
        Assert.Equal(2u, ack!.ItemCount);
        Assert.Equal(BacnetResultFlags.LastItem, ack.ResultFlags);
        Assert.Equal(2u, ack.FirstSequenceNumber);
        Assert.Equal(2f, GetRecordValue(ack, 0));
        Assert.Equal(3f, GetRecordValue(ack, 1));
    }

    [Fact]
    public async Task ReadRange_BySequenceNumber_ReturnsRecordsAfterReference()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 1f,
            new DateTime(2026, 7, 20, 11, 0, 0), 2f,
            new DateTime(2026, 7, 20, 12, 0, 0), 3f);

        var ack = await SendReadRangeAsync(
            BacnetConfirmedServiceRequest.ReadRange.CreateBySequenceNumber(
                tl.ObjectId,
                BacnetPropertyIdentifier.LogBuffer,
                referenceSequenceNumber: 2,
                count: 1));

        Assert.NotNull(ack);
        Assert.Equal(1u, ack!.ItemCount);
        Assert.Equal(3u, ack.FirstSequenceNumber);
        Assert.Equal(3f, GetRecordValue(ack, 0));
    }

    [Fact]
    public async Task ReadRange_ByTimePositiveCount_ReturnsRecordsAfterReference()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 1f,
            new DateTime(2026, 7, 20, 11, 0, 0), 2f,
            new DateTime(2026, 7, 20, 12, 0, 0), 3f);

        var ack = await SendReadRangeAsync(
            BacnetConfirmedServiceRequest.ReadRange.CreateByTime(
                tl.ObjectId,
                BacnetPropertyIdentifier.LogBuffer,
                BacnetDateTime.FromDateTime(new DateTime(2026, 7, 20, 10, 30, 0)),
                count: 2));

        Assert.NotNull(ack);
        Assert.Equal(2u, ack!.ItemCount);
        Assert.Equal(2u, ack.FirstSequenceNumber);
        Assert.Equal(2f, GetRecordValue(ack, 0));
        Assert.Equal(3f, GetRecordValue(ack, 1));
    }

    [Fact]
    public async Task ReadRange_ByTimeNegativeCount_ReturnsRecordsBeforeReference()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 1f,
            new DateTime(2026, 7, 20, 11, 0, 0), 2f,
            new DateTime(2026, 7, 20, 12, 0, 0), 3f);

        var ack = await SendReadRangeAsync(
            BacnetConfirmedServiceRequest.ReadRange.CreateByTime(
                tl.ObjectId,
                BacnetPropertyIdentifier.LogBuffer,
                BacnetDateTime.FromDateTime(new DateTime(2026, 7, 20, 11, 30, 0)),
                count: -2));

        Assert.NotNull(ack);
        Assert.Equal(2u, ack!.ItemCount);
        Assert.Equal(1u, ack.FirstSequenceNumber);
        Assert.Equal(1f, GetRecordValue(ack, 0));
        Assert.Equal(2f, GetRecordValue(ack, 1));
    }

    [Fact]
    public async Task ClientTransactionHandler_ReadRangeAsync_ReturnsDecodedAck()
    {
        var tl = CreateTrendLogWithRecords(
            new DateTime(2026, 7, 20, 10, 0, 0), 10f,
            new DateTime(2026, 7, 20, 11, 0, 0), 20f);

        var remoteAddr = new BacnetAddress(0, new byte[] { 192, 168, 1, 10, 0xBA, 0xC0 });
        var loopback = new HandlerLoopbackSender(_handler, _capture, remoteAddr);
        var txHandler = new ClientTransactionHandler(
            NullLogger<ClientTransactionHandler>.Instance,
            loopback,
            new BacnetDriverConfig(),
            _database,
            _deviceId);
        loopback.Bind(txHandler);

        var device = new BacnetDevice(100, remoteAddr);

        var ack = (await txHandler.ReadRangeAsync(
            device,
            BacnetConfirmedServiceRequest.ReadRange.CreateAllRecords(tl.ObjectId, BacnetPropertyIdentifier.LogBuffer))).Value;

        Assert.NotNull(ack);
        Assert.Equal(2u, ack!.ItemCount);
        Assert.Equal(10f, GetRecordValue(ack, 0));
        Assert.Equal(20f, GetRecordValue(ack, 1));
    }

    private async Task<BacnetConfirmedServiceAck.ReadRange?> SendReadRangeAsync(
        BacnetConfirmedServiceRequest.ReadRange request)
    {
        var apdu = EncodeReadRangeRequestApdu(request);
        var remoteAddr = new BacnetAddress(0, new byte[] { 192, 168, 1, 5, 0xBA, 0xC0 });

        await _handler.HandleIncomingMessageAsync(_capture, remoteAddr, BacnetPduType.ConfirmedRequest, apdu);

        Assert.NotNull(_capture.LastPayload);
        var pduType = (BacnetPduType)(_capture.LastPayload![0] >> 4);
        Assert.Equal(BacnetPduType.ComplexAck, pduType);

        return DecodeReadRangeAckBody(_capture.LastPayload);
    }

    private static BacnetConfirmedServiceAck.ReadRange? DecodeReadRangeAckBody(byte[] payload)
    {
        var reader = new BacnetReader(payload.AsSpan(3));
        ReadRangeAck.TryDecode(ref reader, out var ack);
        return ack;
    }

    private TrendLogObject CreateTrendLogWithRecords(params object[] timeValuePairs)
    {
        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, (uint)(_database.GetAllObjects().Count() + 1));
        _database.AddOrUpdateObject(tlId, "Trend Log");
        var tl = (TrendLogObject)_database.GetObject(tlId)!;

        var buffer = tl.GetProperty<LogBufferProperty>()!;
        buffer.Records.Clear();

        uint total = 0;
        for (int i = 0; i + 1 < timeValuePairs.Length; i += 2)
        {
            var time = (DateTime)timeValuePairs[i];
            var value = (float)timeValuePairs[i + 1];
            total++;
            buffer.Records.Add(new BacnetLogRecord(
                BacnetDateTime.FromDateTime(time),
                BacnetValue.FromReal(value),
                default));
        }

        tl.SetProperty(BacnetPropertyIdentifier.TotalRecordCount, BacnetValue.FromUnsigned(total));
        tl.SetProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned((uint)buffer.Records.Count));
        return tl;
    }

    private static float GetRecordValue(BacnetConfirmedServiceAck.ReadRange ack, int index)
    {
        var item = ack.ItemData.Span[index];
        Assert.IsType<BacnetLogRecord>(item.RawValue);
        var record = (BacnetLogRecord)item.RawValue!;
        Assert.NotNull(record.Value);
        return (float)record.Value.Value.RawValue!;
    }

    private static byte[] EncodeReadRangeRequestApdu(BacnetConfirmedServiceRequest.ReadRange request)
    {
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        Assert.True(ReadRange.TryEncode(ref writer, request));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = 0x01;
        apdu[3] = (byte)BacnetConfirmedServiceChoice.ReadRange;
        buffer.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private sealed class CaptureSender : IBacnetSender
    {
        public byte[]? LastPayload { get; private set; }

        public void Reset() => LastPayload = null;

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            LastPayload = payload.ToArray();
            return Task.CompletedTask;
        }
    }

    private sealed class HandlerLoopbackSender : IBacnetSender
    {
        private readonly DeviceDatabaseHandler _handler;
        private readonly CaptureSender _capture;
        private readonly BacnetAddress _remote;
        private ClientTransactionHandler? _txHandler;

        public HandlerLoopbackSender(DeviceDatabaseHandler handler, CaptureSender capture, BacnetAddress remote)
        {
            _handler = handler;
            _capture = capture;
            _remote = remote;
        }

        public void Bind(ClientTransactionHandler txHandler) => _txHandler = txHandler;

        public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            int npduConsumed = 0;
            if (_txHandler == null)
            {
                return;
            }

            var apdu = payload.Slice(npduConsumed);
            var pduType = (BacnetPduType)(apdu.Span[0] >> 4);
            _capture.Reset();
            await _handler.HandleIncomingMessageAsync(_capture, _remote, pduType, apdu);

            int ackNpduConsumed = 0;
            if (_capture.LastPayload == null)
            {
                return;
            }

            var ackApdu = _capture.LastPayload.AsMemory(ackNpduConsumed);
            var ackPduType = (BacnetPduType)(ackApdu.Span[0] >> 4);
            await _txHandler.HandleIncomingMessageAsync(_capture, _remote, ackPduType, ackApdu);
        }
    }
}
