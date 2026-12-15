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
    public async Task<bool> SubscribeCovAsync(BacnetDevice device, BacnetObjectId objectId, uint processId, uint lifetime)
    {
        var invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var address = ResolveAddress(device);
        var key = (address.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);
        try
        {
            var request = new BacnetConfirmedServiceRequest.SubscribeCov(processId, objectId,
                lifetime == 0 ? null : false, lifetime == 0 ? null : lifetime);
            var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.SubscribeCov, invokeId,
                (ref BacnetWriter writer) => SubscribeCovCodec.TryEncode(ref writer, request));
            if (payload.Length == 0) throw new InvalidOperationException("Cannot encode SubscribeCOV.");
            await _sender.SendAsync(address, payload, SendOptions(device));
            await tcs.Task.WaitAsync(TimeSpan.FromMilliseconds(GetTransactionTimeoutMs()));
            return true;
        }
        finally { _activeTransactions.TryRemove(key, out _); }
    }

    public async Task<bool> WritePropertyAsync(BacnetDevice device, BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId, BacnetValue value,
        uint? arrayIndex = null, BacnetPriority? priority = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.WriteProperty(
            objectId, propertyId, value, arrayIndex, priority);

        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.WriteProperty, invokeId,
            (ref BacnetWriter w) => IO.Codecs.WriteProperty.TryEncode(ref w, req));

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
            throw new BacnetProtocolException($"WriteProperty Timed Out ({objectId}.{propertyId})");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<bool> WritePropertyMultipleAsync(BacnetDevice device, WriteAccessSpecification[] specifications)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.WritePropertyMultiple(specifications);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.WritePropertyMultiple, invokeId,
            (ref BacnetWriter w) => WritePropertyMultiple.TryEncode(ref w, req));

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
            throw new BacnetProtocolException("WritePropertyMultiple Timed Out");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<bool> AddListElementAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        BacnetValue[] listOfElements,
        uint? arrayIndex = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.AddListElement(objectId, propertyId, listOfElements, arrayIndex);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.AddListElement, invokeId,
            (ref BacnetWriter w) => AddListElementCodec.TryEncode(ref w, req));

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
            throw new BacnetProtocolException($"AddListElement Timed Out ({objectId}.{propertyId})");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }

    public async Task<bool> RemoveListElementAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        BacnetValue[] listOfElements,
        uint? arrayIndex = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var req = new BacnetConfirmedServiceRequest.RemoveListElement(objectId, propertyId, listOfElements, arrayIndex);
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.RemoveListElement, invokeId,
            (ref BacnetWriter w) => RemoveListElementCodec.TryEncode(ref w, req));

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
            throw new BacnetProtocolException($"RemoveListElement Timed Out ({objectId}.{propertyId})");
        }
        finally
        {
            _activeTransactions.TryRemove(key, out _);
        }
    }
    public async Task<byte[]?> ReadPropertyAsync(BacnetDevice device, BacnetObjectId objectId, BacnetPropertyIdentifier propertyId, uint? index = null)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.ReadProperty, invokeId, (ref BacnetWriter w) => {
            return ReadProperty.TryEncode(ref w, new BacnetConfirmedServiceRequest.ReadProperty(objectId, propertyId, index));
        });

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
            return await tcs.Task;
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

    public async Task<ReadAccessResult[]?> ReadPropertyMultipleAsync(BacnetDevice device, BacnetObjectId objectId, params BacnetPropertyIdentifier[] properties)
    {
        byte invokeId = device.GetNextInvokeId();
        var tcs = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolvedAddress = ResolveAddress(device);
        var key = (resolvedAddress.ToString(), invokeId);
        _activeTransactions[key] = new TransactionState(tcs);

        var specs = new[] { new ReadAccessSpecification(objectId, properties.Select(p => new BacnetPropertyReference(p)).ToArray()) };
        
        var payload = BuildConfirmedPayload(device, BacnetConfirmedServiceChoice.ReadPropertyMultiple, invokeId, (ref BacnetWriter w) => {
            return ReadPropertyMultiple.TryEncode(ref w, new BacnetConfirmedServiceRequest.ReadPropertyMultiple(specs));
        });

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
            return DecodeReadPropertyMultipleAck(response);
        }
        catch (Exception) { return null; }
        finally { _activeTransactions.TryRemove(key, out _); }
    }
}
