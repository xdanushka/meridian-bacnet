using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using Bacnet.Client.Database;



namespace Bacnet.Client;

public partial class ClientTransactionHandler : IBacnetServiceHandler
{
    private readonly ILogger _logger;
    private readonly IBacnetSender _sender;
    private readonly BacnetDriverConfig _config;
    private readonly BacnetObjectDatabase? _database;
    private readonly BacnetObjectId? _deviceId;
    private readonly IBacnetWindowSizeStrategy _windowStrategy = new DefaultWindowSizeStrategy();
    private readonly ConcurrentDictionary<(string Address, byte InvokeId), TransactionState> _activeTransactions = new();

    public string Name => "ClientTransactionHandler";

    public ClientTransactionHandler(
        ILogger logger, 
        IBacnetSender sender, 
        BacnetDriverConfig config, 
        BacnetObjectDatabase? database = null, 
        BacnetObjectId? deviceId = null)
    {
        _logger = logger;
        _sender = sender;
        _config = config;
        _database = database;
        _deviceId = deviceId;
    }

    private int GetTransactionTimeoutMs()
    {
        if (_database != null && _deviceId.HasValue)
        {
            var deviceObj = _database.GetObject(_deviceId.Value);
            if (deviceObj != null)
            {
                var timeoutVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.ApduTimeout);
                if (timeoutVal != null && timeoutVal.Value.RawValue != null)
                {
                    return (int)Convert.ToInt32(timeoutVal.Value.RawValue);
                }
            }
        }
        return _config.TimeoutMs;
    }

    private BacnetAddress ResolveAddress(BacnetDevice device)
    {
        if (_database != null && _deviceId.HasValue)
        {
            var deviceObj = _database.GetObject(_deviceId.Value);
            if (deviceObj != null)
            {
                var bindingVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
                if (bindingVal != null && bindingVal.Value.RawValue is BacnetAddressBinding[] bindings)
                {
                    var targetOid = new BacnetObjectId(BacnetObjectType.Device, device.Instance);
                    var match = System.Linq.Enumerable.FirstOrDefault(bindings, b => b.DeviceIdentifier == targetOid);
                    if (match != default(BacnetAddressBinding))
                    {
                        return match.DeviceAddress;
                    }
                }
            }
        }
        return device.Address;
    }


    public async Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
    {
        if (pduType == BacnetPduType.SimpleAck)
        {
            HandleSimpleAck(source, apdu.Span);
            return true;
        }
        else if (pduType == BacnetPduType.ComplexAck)
        {
            HandleComplexAck(source, apdu.Span);
            return true;
        }
        else if (pduType == BacnetPduType.Error || pduType == BacnetPduType.Abort || pduType == BacnetPduType.Reject)
        {
            HandleTransactionError(source, apdu.Span);
            return true;
        }

        return false;
    }

    private void HandleSimpleAck(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (!BacnetApduCodec.TryDecodeSimpleAckHeader(apdu, out byte invokeId, out _, out _)) return;
        var key = (source.ToString(), invokeId);
        if (_activeTransactions.TryGetValue(key, out var state))
            state.Tcs.TrySetResult(Array.Empty<byte>());
    }

    private void HandleTransactionError(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (apdu.Length < 2) return;
        byte b0 = apdu[0];
        var type = (BacnetPduType)(b0 >> 4);
        byte invokeId = apdu[1];

        if (!_activeTransactions.TryGetValue((source.ToString(), invokeId), out var state)) return;

        try
        {
            switch (type)
            {
                case BacnetPduType.Error:
                    if (BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out var choice, out int consumed))
                    {
                        var reader = new BacnetReader(apdu.Slice(consumed));
                        if (BacnetErrorPduBodyCodec.TryDecode(ref reader, choice, out var error, out _, out var elementError))
                        {
                            var message = elementError is { FirstFailedElementNumber: > 0 } element
                                ? $"{choice} Error: {error.ErrorClass} - {error.ErrorCode} (first failed element {element.FirstFailedElementNumber})"
                                : $"{choice} Error: {error.ErrorClass} - {error.ErrorCode}";
                            state.Tcs.TrySetException(new BacnetProtocolException(message, error));
                            return;
                        }
                    }
                    break;
                case BacnetPduType.Reject:
                    if (BacnetApduCodec.TryDecodeRejectPdu(apdu, out _, out var rejectReason))
                    {
                        state.Tcs.TrySetException(new BacnetProtocolException($"Reject Received: Reason={rejectReason}"));
                        return;
                    }
                    break;
                case BacnetPduType.Abort:
                    if (BacnetApduCodec.TryDecodeAbortPdu(apdu, out _, out var abortReason))
                    {
                        state.Tcs.TrySetException(new BacnetProtocolException($"Abort Received: Reason={abortReason}"));
                        return;
                    }
                    break;
            }
        }
        catch { /* Fallback to generic */ }

        state.Tcs.TrySetException(new BacnetProtocolException("Device Error."));
    }

    private void HandleComplexAck(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (!BacnetApduCodec.TryDecodeComplexAckHeader(apdu, out byte invokeId, out byte? seqNum, out byte? proposedWindow, out _, out int headerLen)) return;
        
        var key = (source.ToString(), invokeId);
        if (!_activeTransactions.TryGetValue(key, out var state)) return;

        var payload = apdu.Slice(headerLen);
        bool isSegmented = (apdu[0] & 0x08) != 0;
        bool moreFollows = (apdu[0] & 0x04) != 0;

        if (isSegmented)
        {
            state.AppendSegment(seqNum ?? 0, payload.ToArray());
            byte actualWindowSize = _windowStrategy.CalculateActualWindowSize(proposedWindow ?? 1, _config.GetMaxSegments());
            if (!moreFollows || (seqNum.HasValue && (seqNum.Value + 1) % actualWindowSize == 0))
                SendSegmentAck(source, invokeId, seqNum ?? 0, actualWindowSize);
            
            if (!moreFollows)
            {
                var fullPayload = state.GetFullPayload();
                state.Tcs.TrySetResult(fullPayload);
            }
        }
        else 
        { 
            state.Tcs.TrySetResult(payload.ToArray());
        }
    }

    private void SendSegmentAck(BacnetAddress destination, byte invokeId, byte seqNum, byte actualWindowSize)
    {
        Span<byte> buffer = stackalloc byte[16];
        if (BacnetNpduCodec.TryEncode(buffer, new BacnetNpdu(false, false, 0), out int npduLen))
        {
            var writer = new BacnetWriter(buffer.Slice(npduLen));
            if (BacnetApduCodec.TryEncodeSegmentAck(ref writer, false, false, invokeId, seqNum, actualWindowSize))
                _ = _sender.SendAsync(destination, buffer.Slice(0, npduLen + writer.WrittenBytes).ToArray());
        }
    }

    private static BacnetObjectId? DecodeCreateObjectAck(byte[] response)
    {
        var reader = new BacnetReader(response);
        if (CreateObjectAck.TryDecode(ref reader, out var ack) && ack != null)
        {
            return ack.ObjectIdentifier;
        }

        return null;
    }

    private static BacnetConfirmedServiceAck.ReadRange? DecodeReadRangeAck(byte[] response)
    {
        var reader = new BacnetReader(response);
        if (ReadRangeAck.TryDecode(ref reader, out var ack))
            return ack;

        return null;
    }

    private static ReadAccessResult[]? DecodeReadPropertyMultipleAck(byte[] response)
    {
        var reader = new BacnetReader(response);
        if (ReadPropertyMultipleAck.TryDecode(ref reader, out var ack) && ack != null)
        {
            return ack.ListOfReadAccessResults.ToArray();
        }
        return null;
    }

    private delegate bool ServiceEncoder(ref BacnetWriter writer);

    private byte[] BuildConfirmedPayload(BacnetDevice device, BacnetConfirmedServiceChoice choice, byte invokeId, ServiceEncoder encoder)
    {
        Span<byte> buffer = stackalloc byte[1500];
        BacnetAddress? destinationRoute = device.GatewayEndpoint != null ? device.Address : null;
        var npdu = new BacnetNpdu(false, true, 0, destinationRoute);

        if (BacnetNpduCodec.TryEncode(buffer, npdu, out int npduLen))
        {
            var writer = new BacnetWriter(buffer.Slice(npduLen));
            if (BacnetApduCodec.TryEncodeConfirmedRequest(ref writer, false, false, _config.SegmentationSupported,
                _config.MaxSegmentsChoice, _config.MaxApduChoice, invokeId) && writer.TryWriteByte((byte)choice) && encoder(ref writer))
                return buffer.Slice(0, npduLen + writer.WrittenBytes).ToArray();
        }
        return Array.Empty<byte>();
    }

    private class TransactionState
    {
        public TaskCompletionSource<byte[]> Tcs { get; }
        private readonly List<(byte Seq, byte[] Data)> _segments = new();
        public TransactionState(TaskCompletionSource<byte[]> tcs) => Tcs = tcs;
        public void AppendSegment(byte seq, byte[] data) => _segments.Add((seq, data));
        public byte[] GetFullPayload()
        {
            var sorted = _segments.OrderBy(s => s.Seq).ToList();
            var result = new byte[sorted.Sum(s => s.Data.Length)];
            int pos = 0;
            foreach (var s in sorted) { s.Data.CopyTo(result, pos); pos += s.Data.Length; }
            return result;
        }
    }
}
