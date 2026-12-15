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

public partial class ClientTransactionHandler
{
    public async Task<bool> DeviceCommunicationControlAsync(
        BacnetDevice device,
        BacnetEnableDisableChoice enableDisable,
        ushort? timeDuration = null,
        string? password = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.DeviceCommunicationControl(enableDisable, timeDuration, password);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.DeviceCommunicationControl, invokeId,
            (ref BacnetWriter w) => DeviceCommunicationControlCodec.TryEncode(ref w, req));

        if (payload.Length == 0)
        {
            _activeTransactions.TryRemove(key, out _);
            return false;
        }

        await _sender.SendAsync(resolvedAddress, payload, SendOptions(device));

        try
        {
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            cts.Token.Register(() => tcs.TrySetCanceled());
            await tcs.Task;
            return true;
        }
        catch (OperationCanceledException)
        {
            throw new BacnetProtocolException("DeviceCommunicationControl Timed Out");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<bool> ConfirmedTextMessageAsync(
        BacnetDevice device,
        BacnetObjectId textMessageSourceDevice,
        string message,
        BacnetMessagePriority messagePriority = BacnetMessagePriority.Normal,
        BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice? messageClass = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(
            textMessageSourceDevice,
            messagePriority,
            message,
            messageClass);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.ConfirmedTextMessage, invokeId,
            (ref BacnetWriter w) => TextMessageCodec.TryEncode(ref w, req));

        if (payload.Length == 0)
        {
            _activeTransactions.TryRemove(key, out _);
            return false;
        }

        await _sender.SendAsync(resolvedAddress, payload, SendOptions(device));

        try
        {
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            cts.Token.Register(() => tcs.TrySetCanceled());
            await tcs.Task;
            return true;
        }
        catch (OperationCanceledException)
        {
            throw new BacnetProtocolException("ConfirmedTextMessage Timed Out");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<BacnetObjectId> CreateObjectAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier specifier,
        BacnetPropertyValue[]? listOfInitialValues = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.CreateObject(specifier, listOfInitialValues);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.CreateObject, invokeId,
            (ref BacnetWriter w) => CreateObjectCodec.TryEncode(ref w, req));

        if (payload.Length == 0)
        {
            _activeTransactions.TryRemove(key, out _);
            throw new BacnetProtocolException("Failed to encode CreateObject request");
        }

        await _sender.SendAsync(resolvedAddress, payload, SendOptions(device));

        try
        {
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            cts.Token.Register(() => tcs.TrySetCanceled());
            var response = await tcs.Task;
            var createdId = DecodeCreateObjectAck(response);
            if (!createdId.HasValue)
            {
                throw new BacnetProtocolException("CreateObject received an invalid Complex-ACK");
            }

            return createdId.Value;
        }
        catch (OperationCanceledException)
        {
            throw new BacnetProtocolException("CreateObject Timed Out");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<bool> DeleteObjectAsync(BacnetDevice device, BacnetObjectId objectId)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.DeleteObject(objectId);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.DeleteObject, invokeId,
            (ref BacnetWriter w) => DeleteObjectCodec.TryEncode(ref w, req));

        if (payload.Length == 0)
        {
            _activeTransactions.TryRemove(key, out _);
            return false;
        }

        await _sender.SendAsync(resolvedAddress, payload, SendOptions(device));

        try
        {
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            cts.Token.Register(() => tcs.TrySetCanceled());
            await tcs.Task;
            return true;
        }
        catch (OperationCanceledException)
        {
            throw new BacnetProtocolException($"DeleteObject Timed Out ({objectId})");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }
    public async Task<BacnetConfirmedServiceAck.ReadRange?> ReadRangeAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.ReadRange request)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.ReadRange, invokeId,
            (ref BacnetWriter w) => IO.Codecs.ReadRange.TryEncode(ref w, request));

        if (payload.Length == 0)
        {
            _activeTransactions.TryRemove(key, out _);
            return null;
        }

        await _sender.SendAsync(resolvedAddress, payload, SendOptions(device));

        try
        {
            using var cts = new CancellationTokenSource(GetTransactionTimeoutMs());
            cts.Token.Register(() => tcs.TrySetCanceled());
            var response = await tcs.Task;
            return DecodeReadRangeAck(response);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }
}
