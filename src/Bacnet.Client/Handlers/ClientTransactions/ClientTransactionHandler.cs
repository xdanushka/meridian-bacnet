using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Client.Network;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using Bacnet.Client.Database;
namespace Bacnet.Client;
/// <summary>
/// The BACnet client: sends confirmed and unconfirmed requests to remote devices and matches the
/// answers. Every confirmed request returns a <see cref="BacnetResponse"/> or
/// <see cref="BacnetResponse{T}"/>: timeouts, Error, Reject and Abort PDUs, missing routes and
/// cancellation are statuses, not exceptions. Exceptions are left for programming errors.
/// </summary>
public partial class ClientTransactionHandler : IBacnetServiceHandler
{
    private readonly ILogger _logger;
    private readonly IBacnetSender _sender;
    private readonly BacnetDriverConfig _config;
    private readonly BacnetObjectDatabase? _database;
    private readonly BacnetObjectId? _deviceId;
    private readonly TimeProvider _time;
    private readonly IBacnetWindowSizeStrategy _windowStrategy = new DefaultWindowSizeStrategy();
    private readonly ConcurrentDictionary<(string Address, byte InvokeId), TransactionState> _activeTransactions = new();
    /// <inheritdoc />
    public string Name => "ClientTransactionHandler";
    /// <summary>Creates the client.</summary>
    /// <param name="logger">Logger.</param>
    /// <param name="sender">Where requests are sent (a <see cref="BacnetNode"/>, or a station of a virtual network).</param>
    /// <param name="config">Default timeout, max APDU and segmentation accepted.</param>
    /// <param name="database">The local device's database, when the client belongs to a local device (for APDU_Timeout and Device_Address_Binding).</param>
    /// <param name="deviceId">The local device.</param>
    /// <param name="timeProvider">Clock for timeouts (tests use a fake one).</param>
    public ClientTransactionHandler(
        ILogger logger,
        IBacnetSender sender,
        BacnetDriverConfig config,
        BacnetObjectDatabase? database = null,
        BacnetObjectId? deviceId = null,
        TimeProvider? timeProvider = null)
    {
        _logger = logger;
        _sender = sender;
        _config = config;
        _database = database;
        _deviceId = deviceId;
        _time = timeProvider ?? TimeProvider.System;
    }
    /// <summary>Number of confirmed requests waiting for an answer.</summary>
    public int OpenTransactions => _activeTransactions.Count;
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
    /// <inheritdoc />
    public Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
    {
        switch (pduType)
        {
            // Claim a reply only when it belongs to one of this client's requests, so several
            // clients (and a local device's own client) can share a node.
            case BacnetPduType.SimpleAck:
                return Task.FromResult(HandleSimpleAck(source, apdu.Span));
            case BacnetPduType.ComplexAck:
                return Task.FromResult(HandleComplexAck(source, apdu.Span));
            case BacnetPduType.Error or BacnetPduType.Abort or BacnetPduType.Reject:
                return Task.FromResult(HandleTransactionError(source, apdu.Span));
            default:
                return Task.FromResult(false);
        }
    }
    private bool HandleSimpleAck(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (!BacnetApduCodec.TryDecodeSimpleAckHeader(apdu, out byte invokeId, out _, out _)) return false;
        if (!_activeTransactions.TryGetValue((source.ToString(), invokeId), out var state)) return false;
        state.Tcs.TrySetResult(BacnetResponse<byte[]>.Ok(Array.Empty<byte>()));
        return true;
    }
    private bool HandleTransactionError(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (apdu.Length < 2) return false;
        var type = (BacnetPduType)(apdu[0] >> 4);
        byte invokeId = apdu[1];
        if (!_activeTransactions.TryGetValue((source.ToString(), invokeId), out var state)) return false;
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
                        state.Tcs.TrySetResult(new BacnetResponse<byte[]> { Status = BacnetResponseStatus.Error, Error = error, Message = message });
                        return true;
                    }
                }
                state.Tcs.TrySetResult(BacnetResponse<byte[]>.Failed(BacnetResponseStatus.Error, "The device answered with an Error that could not be decoded."));
                return true;
            case BacnetPduType.Reject:
                BacnetApduCodec.TryDecodeRejectPdu(apdu, out _, out var rejectReason);
                state.Tcs.TrySetResult(new BacnetResponse<byte[]> { Status = BacnetResponseStatus.Reject, RejectReason = rejectReason, Message = $"Rejected: {(BacnetRejectReason)rejectReason}" });
                return true;
            case BacnetPduType.Abort:
                BacnetApduCodec.TryDecodeAbortPdu(apdu, out _, out var abortReason);
                state.Tcs.TrySetResult(new BacnetResponse<byte[]> { Status = BacnetResponseStatus.Abort, AbortReason = abortReason, Message = $"Aborted: reason {abortReason}" });
                return true;
        }
        return true;
    }
    private bool HandleComplexAck(BacnetAddress source, ReadOnlySpan<byte> apdu)
    {
        if (!BacnetApduCodec.TryDecodeComplexAckHeader(apdu, out byte invokeId, out byte? seqNum, out byte? proposedWindow, out _, out int headerLen)) return false;
        if (!_activeTransactions.TryGetValue((source.ToString(), invokeId), out var state)) return false;
        var payload = apdu.Slice(headerLen);
        bool isSegmented = (apdu[0] & 0x08) != 0;
        bool moreFollows = (apdu[0] & 0x04) != 0;
        if (!isSegmented)
        {
            state.Tcs.TrySetResult(BacnetResponse<byte[]>.Ok(payload.ToArray()));
            return true;
        }
        byte actualWindowSize = _windowStrategy.CalculateActualWindowSize(proposedWindow ?? 1, _config.GetMaxSegments());
        var outcome = state.AcceptSegment(seqNum ?? 0, payload, actualWindowSize, moreFollows);
        switch (outcome)
        {
            case SegmentOutcome.Duplicate:
            case SegmentOutcome.Gap:
                // Clause 5.4.5.4: a duplicate or out-of-order segment is answered with a negative
                // Segment-ACK for the last segment received in order, so the server resends from there.
                SendSegmentAck(source, invokeId, state.LastSequence, actualWindowSize, negative: true);
                return true;
            case SegmentOutcome.WindowFull:
                SendSegmentAck(source, invokeId, state.LastSequence, actualWindowSize, negative: false);
                return true;
            case SegmentOutcome.Complete:
                SendSegmentAck(source, invokeId, state.LastSequence, actualWindowSize, negative: false);
                state.Tcs.TrySetResult(BacnetResponse<byte[]>.Ok(state.GetFullPayload()));
                return true;
            case SegmentOutcome.TooMany:
                state.Tcs.TrySetResult(new BacnetResponse<byte[]> { Status = BacnetResponseStatus.Abort, AbortReason = 7, Message = "Aborted: the response has more segments than the client accepts." });
                return true;
        }
        return true;
    }
    private void SendSegmentAck(BacnetAddress destination, byte invokeId, byte seqNum, byte actualWindowSize, bool negative)
    {
        Span<byte> buffer = stackalloc byte[16];
        var writer = new BacnetWriter(buffer);
        if (BacnetApduCodec.TryEncodeSegmentAck(ref writer, negative, false, invokeId, seqNum, actualWindowSize))
            _ = _sender.SendAsync(destination, buffer.Slice(0, writer.WrittenBytes).ToArray());
    }
    private delegate bool ServiceEncoder(ref BacnetWriter writer);
    /// <summary>
    /// Sends one confirmed request and waits for its answer. Returns the service-ACK body (empty
    /// for a Simple-ACK) or the failure.
    /// </summary>
    private async Task<BacnetResponse<byte[]>> SendConfirmedAsync(
        BacnetDevice device,
        BacnetConfirmedServiceChoice choice,
        ServiceEncoder encoder,
        BacnetRequestOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (cancellationToken.IsCancellationRequested)
        {
            return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.Cancelled, $"{choice} cancelled");
        }
        var address = ResolveAddress(device);
        var addressKey = address.ToString();
        var state = new TransactionState { Address = address };
        if (!TryReserveInvokeId(device, addressKey, state, out var invokeId))
        {
            return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.TooManyRequests, $"{choice}: 256 requests are already open to {address}");
        }
        var key = (addressKey, invokeId);
        try
        {
            var payload = BuildConfirmedPayload(device, choice, invokeId, encoder);
            if (payload.Length == 0)
            {
                return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.TooLarge, $"{choice} request could not be encoded in one APDU");
            }
            if (device.MaxApdu > 0 && payload.Length > device.MaxApdu)
            {
                return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.TooLarge, $"{choice} request has {payload.Length} bytes; the device accepts {device.MaxApdu}");
            }
            var timeout = options?.Timeout ?? TimeSpan.FromMilliseconds(GetTransactionTimeoutMs());
            using var timeoutSource = new CancellationTokenSource(timeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);
            using var registration = linked.Token.Register(() => state.Tcs.TrySetResult(cancellationToken.IsCancellationRequested
                ? BacnetResponse<byte[]>.Failed(BacnetResponseStatus.Cancelled, $"{choice} cancelled")
                : BacnetResponse<byte[]>.Failed(BacnetResponseStatus.Timeout, $"{choice} to {address} timed out after {timeout.TotalMilliseconds:0} ms")));
            try
            {
                await _sender.SendAsync(address, payload, SendOptions(device), cancellationToken).ConfigureAwait(false);
            }
            catch (BacnetNoRouteException ex)
            {
                return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.NoRoute, ex.Message);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return BacnetResponse<byte[]>.Failed(BacnetResponseStatus.Cancelled, $"{choice} cancelled");
            }
            return await state.Tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }
    /// <summary>
    /// Ends every open request to devices on <paramref name="network"/> with <paramref name="status"/>
    /// (S9: a router rejected the network or is busy, so waiting for the timeout is pointless).
    /// </summary>
    public int FailTransactionsToNetwork(ushort network, BacnetResponseStatus status, string message)
    {
        var failed = 0;
        foreach (var state in _activeTransactions.Values)
        {
            if (state.Address.NetworkNumber == network && state.Tcs.TrySetResult(BacnetResponse<byte[]>.Failed(status, message)))
            {
                failed++;
            }
        }
        return failed;
    }
    /// <summary>M11: an invoke ID that has no open request to this address.</summary>
    private bool TryReserveInvokeId(BacnetDevice device, string address, TransactionState state, out byte invokeId)
    {
        for (var attempt = 0; attempt < 256; attempt++)
        {
            invokeId = device.GetNextInvokeId();
            if (_activeTransactions.TryAdd((address, invokeId), state))
            {
                return true;
            }
        }
        invokeId = 0;
        return false;
    }
    private async Task<BacnetResponse> SendSimpleAsync(BacnetDevice device, BacnetConfirmedServiceChoice choice, ServiceEncoder encoder, BacnetRequestOptions? options, CancellationToken cancellationToken) =>
        (await SendConfirmedAsync(device, choice, encoder, options, cancellationToken).ConfigureAwait(false)).WithoutValue();
    private delegate bool AckDecoder<T>(ref BacnetReader reader, out T? value);
    private async Task<BacnetResponse<T>> SendAndDecodeAsync<T>(BacnetDevice device, BacnetConfirmedServiceChoice choice, ServiceEncoder encoder, AckDecoder<T> decoder, BacnetRequestOptions? options, CancellationToken cancellationToken)
    {
        var response = await SendConfirmedAsync(device, choice, encoder, options, cancellationToken).ConfigureAwait(false);
        if (!response.IsOk)
        {
            return response.As<T>();
        }
        var reader = new BacnetReader(response.Value!);
        return decoder(ref reader, out var value) && value is not null
            ? BacnetResponse<T>.Ok(value)
            : BacnetResponse<T>.Failed(BacnetResponseStatus.InvalidResponse, $"{choice} received an invalid Complex-ACK");
    }
    private byte[] BuildConfirmedPayload(BacnetDevice device, BacnetConfirmedServiceChoice choice, byte invokeId, ServiceEncoder encoder)
    {
        var buffer = new byte[Math.Max(_config.GetMaxApduLength(), 1476) + 64];
        var writer = new BacnetWriter(buffer);
        if (BacnetApduCodec.TryEncodeConfirmedRequest(ref writer, false, false, _config.SegmentationSupported,
            _config.MaxSegmentsChoice, _config.MaxApduChoice, invokeId) && writer.TryWriteByte((byte)choice) && encoder(ref writer))
            return buffer.AsSpan(0, writer.WrittenBytes).ToArray();
        return Array.Empty<byte>();
    }
    /// <summary>Send options for a request to <paramref name="device"/> (its port, when known).</summary>
    private static BacnetSendOptions SendOptions(BacnetDevice? device) => new() { Port = device?.Port };
    private enum SegmentOutcome { Accepted, WindowFull, Complete, Duplicate, Gap, TooMany }
    private sealed class TransactionState
    {
        private readonly List<byte[]> _segments = new();
        private int _expected;
        private int _inWindow;
        public TaskCompletionSource<BacnetResponse<byte[]>> Tcs { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public BacnetAddress Address { get; init; }
        public byte LastSequence { get; private set; }
        /// <summary>
        /// S11: accepts segments strictly in order. Sequence numbers wrap at 256; anything other
        /// than the next expected number is a duplicate (already received) or a gap.
        /// </summary>
        public SegmentOutcome AcceptSegment(byte sequence, ReadOnlySpan<byte> data, byte windowSize, bool moreFollows)
        {
            lock (_segments)
            {
                if (sequence != (byte)_expected)
                {
                    var behind = (byte)((byte)_expected - sequence);
                    return _segments.Count > 0 && behind is > 0 and <= 128 ? SegmentOutcome.Duplicate : SegmentOutcome.Gap;
                }
                if (_segments.Count >= 1024)
                {
                    return SegmentOutcome.TooMany;
                }
                _segments.Add(data.ToArray());
                LastSequence = sequence;
                _expected++;
                _inWindow++;
                if (!moreFollows)
                {
                    return SegmentOutcome.Complete;
                }
                if (_inWindow >= Math.Max((int)windowSize, 1))
                {
                    _inWindow = 0;
                    return SegmentOutcome.WindowFull;
                }
                return SegmentOutcome.Accepted;
            }
        }
        public byte[] GetFullPayload()
        {
            lock (_segments)
            {
                var result = new byte[_segments.Sum(s => s.Length)];
                int pos = 0;
                foreach (var s in _segments) { s.CopyTo(result, pos); pos += s.Length; }
                return result;
            }
        }
    }
}