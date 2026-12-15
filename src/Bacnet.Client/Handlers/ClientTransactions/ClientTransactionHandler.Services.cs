using System;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.Client;

/// <summary>
/// Client requests for remote device management, file access and alarms (ReinitializeDevice,
/// AtomicReadFile, AtomicWriteFile, GetEventInformation, GetAlarmSummary, AcknowledgeAlarm).
/// Failures surface as <see cref="BacnetProtocolException"/> (Error, Reject, Abort or timeout).
/// </summary>
public partial class ClientTransactionHandler
{
    /// <summary>ReinitializeDevice (Clause 16.4); the device answers with a Simple-ACK before restarting.</summary>
    public async Task ReinitializeDeviceAsync(BacnetDevice device, BacnetReinitializedState state, string? password = null)
    {
        var request = new BacnetConfirmedServiceRequest.ReinitializeDevice(state, string.IsNullOrEmpty(password) ? null : password);
        await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.ReinitializeDevice,
            (ref BacnetWriter w) => ReinitializeDeviceCodec.TryEncode(ref w, request)).ConfigureAwait(false);
    }

    /// <summary>AtomicReadFile (Clause 14.1), stream or record access.</summary>
    public async Task<BacnetConfirmedServiceAck.AtomicReadFile> AtomicReadFileAsync(BacnetDevice device, BacnetConfirmedServiceRequest.AtomicReadFile request)
    {
        var response = await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.AtomicReadFile,
            (ref BacnetWriter w) => AtomicReadFileCodec.TryEncodeRequest(ref w, request)).ConfigureAwait(false);
        var reader = new BacnetReader(response);
        return AtomicReadFileCodec.TryDecodeAck(ref reader, out var ack) && ack != null
            ? ack
            : throw new BacnetProtocolException("AtomicReadFile received an invalid Complex-ACK");
    }

    /// <summary>AtomicWriteFile (Clause 14.2), stream or record access. The request must fit in one APDU.</summary>
    public async Task<BacnetConfirmedServiceAck.AtomicWriteFile> AtomicWriteFileAsync(BacnetDevice device, BacnetConfirmedServiceRequest.AtomicWriteFile request)
    {
        var response = await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.AtomicWriteFile,
            (ref BacnetWriter w) => AtomicWriteFileCodec.TryEncodeRequest(ref w, request)).ConfigureAwait(false);
        var reader = new BacnetReader(response);
        return AtomicWriteFileCodec.TryDecodeAck(ref reader, out var ack) && ack != null
            ? ack
            : throw new BacnetProtocolException("AtomicWriteFile received an invalid Complex-ACK");
    }

    /// <summary>GetEventInformation (Clause 13.12); pass the last object of the previous page while MoreEvents is set.</summary>
    public async Task<BacnetConfirmedServiceAck.GetEventInformation> GetEventInformationAsync(BacnetDevice device, BacnetObjectId? lastReceived = null)
    {
        var request = new BacnetConfirmedServiceRequest.GetEventInformation(lastReceived);
        var response = await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.GetEventInformation,
            (ref BacnetWriter w) => AlarmAndEventClientCodec.TryEncodeGetEventInformation(ref w, request)).ConfigureAwait(false);
        var reader = new BacnetReader(response);
        return AlarmAndEventClientCodec.TryDecodeGetEventInformationAck(ref reader, out var ack) && ack != null
            ? ack
            : throw new BacnetProtocolException("GetEventInformation received an invalid Complex-ACK");
    }

    /// <summary>GetAlarmSummary (Clause 13.10, deprecated but still common on older devices).</summary>
    public async Task<BacnetConfirmedServiceAck.GetAlarmSummary> GetAlarmSummaryAsync(BacnetDevice device)
    {
        var response = await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.GetAlarmSummary,
            (ref BacnetWriter _) => true).ConfigureAwait(false);
        var reader = new BacnetReader(response);
        return AlarmAndEventClientCodec.TryDecodeGetAlarmSummaryAck(ref reader, out var ack) && ack != null
            ? ack
            : throw new BacnetProtocolException("GetAlarmSummary received an invalid Complex-ACK");
    }

    /// <summary>AcknowledgeAlarm (Clause 13.5).</summary>
    public async Task AcknowledgeAlarmAsync(BacnetDevice device, BacnetConfirmedServiceRequest.AcknowledgeAlarm request)
    {
        await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.AcknowledgeAlarm,
            (ref BacnetWriter w) => AlarmAndEventClientCodec.TryEncodeAcknowledgeAlarm(ref w, request)).ConfigureAwait(false);
    }

    /// <summary>ReadRange that reports Error, Reject, Abort and timeouts instead of returning null.</summary>
    public async Task<BacnetConfirmedServiceAck.ReadRange> ReadRangeCheckedAsync(BacnetDevice device, BacnetConfirmedServiceRequest.ReadRange request)
    {
        var response = await SendConfirmedAsync(device, BacnetConfirmedServiceChoice.ReadRange,
            (ref BacnetWriter w) => IO.Codecs.ReadRange.TryEncode(ref w, request)).ConfigureAwait(false);
        return DecodeReadRangeAck(response)
            ?? throw new BacnetProtocolException("ReadRange received an invalid Complex-ACK");
    }

    /// <summary>Sends a confirmed request and returns the service-ACK body (empty for a Simple-ACK).</summary>
    private async Task<byte[]> SendConfirmedAsync(BacnetDevice device, BacnetConfirmedServiceChoice choice, ServiceEncoder encoder)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);
        try
        {
            var payload = BuildConfirmedPayload(device, choice, invokeId, encoder);
            if (payload.Length == 0)
            {
                throw new BacnetProtocolException($"Failed to encode {choice} request");
            }

            await _sender.SendAsync(resolvedAddress, payload, SendOptions(device)).ConfigureAwait(false);
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            using var registration = cts.Token.Register(() => tcs.TrySetCanceled());
            return await tcs.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw new BacnetProtocolException($"{choice} Timed Out");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }
}
