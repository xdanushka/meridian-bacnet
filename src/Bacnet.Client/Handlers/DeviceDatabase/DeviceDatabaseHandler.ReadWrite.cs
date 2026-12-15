using Bacnet.Client.Database;
using Bacnet.Client.Database.Alarm;
using Bacnet.Client.Database.Cov;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.ReadRange;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Debug;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;


namespace Bacnet.Client;

public partial class DeviceDatabaseHandler
{
    private async Task DispatchReadAsync(Func<Task> execute, Func<Task> onQueueFull)
    {
        if (_readDispatcher == null)
        {
            await execute().ConfigureAwait(false);
            return;
        }

        await _readDispatcher.EnqueueAsync(new ReadWorkItem
        {
            ExecuteAsync = _ => execute(),
            OnQueueFullAsync = onQueueFull
        }).ConfigureAwait(false);
    }

    private Task SendReadOverloadErrorAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceChoice serviceChoice) =>
        SendErrorAsync(
            sender,
            destination,
            invokeId,
            serviceChoice,
            BacnetErrorClass.Device,
            BacnetErrorCode.DeviceBusy);

    private async Task HandleReadPropertyAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.ReadProperty request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool clientSegmentedResponseAccepted)
    {
        try
        {
            var accessContext = new PropertyAccessContext(
                request.ObjectIdentifier,
                request.PropertyIdentifier,
                request.PropertyArrayIndex,
                BacnetConfirmedServiceChoice.ReadProperty,
                destination);

            var accessResult = await _accessInterceptor.OnReadAsync(accessContext).ConfigureAwait(false);
            if (await TryApplyAccessResultAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.ReadProperty,
                    accessResult).ConfigureAwait(false))
            {
                return;
            }

            var body = EncodeReadPropertyAckBody(request, out var error);
            if (body != null)
            {
                await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReadProperty, body, clientMaxApdu, clientMaxSegments, clientSegmentedResponseAccepted);
            }
            else if (error.HasValue)
            {
                await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReadProperty, (BacnetErrorClass)error.Value.ErrorClass, (BacnetErrorCode)error.Value.ErrorCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send ReadProperty ACK");
        }
    }

    private byte[]? EncodeReadPropertyAckBody(BacnetConfirmedServiceRequest.ReadProperty request, out BacnetError? error)
    {
        error = null;
        var obj = _database.GetObject(request.ObjectIdentifier);
        if (obj == null)
        {
            _logger.LogWarning("ReadProperty error: Object {Obj} not found.", request.ObjectIdentifier);
            error = new BacnetError((ushort)BacnetErrorClass.Object, (ushort)BacnetErrorCode.UnknownObject);
            return null;
        }

        var prop = obj.GetProperty(request.PropertyIdentifier);
        if (prop == null)
        {
            _logger.LogWarning("ReadProperty error: Property {Prop} not found on object {Obj}.", request.PropertyIdentifier, request.ObjectIdentifier);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.UnknownProperty);
            return null;
        }

        if (!prop.CanRead())
        {
            _logger.LogWarning("ReadProperty error: Property {Prop} on object {Obj} is not network accessible.", request.PropertyIdentifier, request.ObjectIdentifier);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.ReadAccessDenied);
            return null;
        }

        BacnetValue resolvedValue = prop.GetValue();
        if (request.PropertyArrayIndex.HasValue)
        {
            var resVal = ResolveValueWithArrayIndex(resolvedValue, request.PropertyArrayIndex.Value, out var idxError);
            if (idxError.HasValue)
            {
                error = idxError.Value;
                return null;
            }
            resolvedValue = resVal!.Value;
        }

        var ack = new BacnetConfirmedServiceAck.ReadProperty(request.ObjectIdentifier, request.PropertyIdentifier, resolvedValue, request.PropertyArrayIndex);
        return BacnetMessageBuilder.BuildReadPropertyAckBody(ack);
    }

    private BacnetValue? ResolveValueWithArrayIndex(BacnetValue val, uint idx, out BacnetError? error)
    {
        error = null;
        if (val.Tag == BacnetApplicationTags.ContextSpecificEncoded && val.RawValue is BacnetObjectId[] oids)
        {
            if (idx == 0) return BacnetValue.FromUnsigned((uint)oids.Length);
            if (idx > 0 && idx <= oids.Length) return BacnetValue.FromObjectId(oids[idx - 1]);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.InvalidArrayIndex);
            return null;
        }
        if (val.Tag == BacnetApplicationTags.ContextSpecificEncoded && val.RawValue is BacnetPropertyIdentifier[] propIds)
        {
            if (idx == 0) return BacnetValue.FromUnsigned((uint)propIds.Length);
            if (idx > 0 && idx <= propIds.Length) return BacnetValue.FromEnumerated((uint)propIds[idx - 1]);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.InvalidArrayIndex);
            return null;
        }
        if (val.Tag == BacnetApplicationTags.ContextSpecificEncoded && val.RawValue is uint[] uints)
        {
            if (idx == 0) return BacnetValue.FromUnsigned((uint)uints.Length);
            if (idx > 0 && idx <= uints.Length) return BacnetValue.FromUnsigned(uints[idx - 1]);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.InvalidArrayIndex);
            return null;
        }
        if (val.Tag == BacnetApplicationTags.ContextSpecificEncoded && val.RawValue is BacnetValue[] vals)
        {
            if (idx == 0) return BacnetValue.FromUnsigned((uint)vals.Length);
            if (idx > 0 && idx <= vals.Length) return vals[idx - 1];
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.InvalidArrayIndex);
            return null;
        }

        error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.PropertyIsNotAnArray);
        return null;
    }

    private async Task HandleReadPropertyMultipleAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.ReadPropertyMultiple request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool clientSegmentedResponseAccepted)
    {
        try
        {
            var (body, serviceResult) = await EncodeReadPropertyMultipleAckBodyAsync(request, destination).ConfigureAwait(false);
            if (serviceResult != null)
            {
                await TryApplyAccessResultAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.ReadPropertyMultiple,
                    serviceResult).ConfigureAwait(false);
                return;
            }

            if (body != null)
            {
                await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReadPropertyMultiple, body, clientMaxApdu, clientMaxSegments, clientSegmentedResponseAccepted);
            }
            else
            {
                _logger.LogWarning("ReadPropertyMultiple ACK body was null!");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send ReadPropertyMultiple ACK");
        }
    }

    private async Task<(byte[]? Body, PropertyAccessResult? ServiceResult)> EncodeReadPropertyMultipleAckBodyAsync(
        BacnetConfirmedServiceRequest.ReadPropertyMultiple request,
        BacnetAddress source)
    {
        var specs = request.ListOfReadAccessSpecifications.ToArray();
        var readAccessResults = new System.Collections.Generic.List<ReadAccessResult>();

        for (int i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var obj = _database.GetObject(spec.ObjectIdentifier);
            var propResults = new System.Collections.Generic.List<BacnetPropertyResult>();

            if (obj == null)
            {
                var refs = spec.ListOfPropertyReferences.ToArray();
                for (int j = 0; j < refs.Length; j++)
                {
                    var propRef = refs[j];
                    var accessContext = new PropertyAccessContext(
                        spec.ObjectIdentifier,
                        propRef.PropertyIdentifier,
                        propRef.PropertyArrayIndex,
                        BacnetConfirmedServiceChoice.ReadPropertyMultiple,
                        source);
                    var accessResult = await _accessInterceptor.OnReadAsync(accessContext).ConfigureAwait(false);
                    if (accessResult.Verdict != PropertyAccessVerdict.Continue)
                    {
                        if (accessResult.Verdict == PropertyAccessVerdict.Error && accessResult.Error.HasValue)
                        {
                            propResults.Add(new BacnetPropertyResult(propRef, new BacnetReadResult(accessResult.Error.Value)));
                            continue;
                        }

                        return (null, accessResult);
                    }

                    var readResult = new BacnetReadResult(new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject));
                    propResults.Add(new BacnetPropertyResult(propRef, readResult));
                }
            }
            else
            {
                var refs = spec.ListOfPropertyReferences.ToArray();
                for (int j = 0; j < refs.Length; j++)
                {
                    var propRef = refs[j];
                    BacnetReadResult readResult;

                    if (propRef.PropertyIdentifier == BacnetPropertyIdentifier.All)
                    {
                        foreach (var prop in obj.GetAllProperties())
                        {
                            var refItem = new BacnetPropertyReference(prop.Key);
                            var accessContext = new PropertyAccessContext(
                                spec.ObjectIdentifier,
                                prop.Key,
                                null,
                                BacnetConfirmedServiceChoice.ReadPropertyMultiple,
                                source);
                            var accessResult = await _accessInterceptor.OnReadAsync(accessContext).ConfigureAwait(false);
                            if (accessResult.Verdict != PropertyAccessVerdict.Continue)
                            {
                                if (accessResult.Verdict == PropertyAccessVerdict.Error && accessResult.Error.HasValue)
                                {
                                    propResults.Add(new BacnetPropertyResult(refItem, new BacnetReadResult(accessResult.Error.Value)));
                                    continue;
                                }

                                return (null, accessResult);
                            }

                            BacnetReadResult resItem;
                            var allPropObj = obj.GetProperty(prop.Key);
                            if (allPropObj != null && !allPropObj.CanRead())
                            {
                                resItem = new BacnetReadResult(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ReadAccessDenied));
                            }
                            else
                            {
                                resItem = new BacnetReadResult(prop.Value);
                            }
                            propResults.Add(new BacnetPropertyResult(refItem, resItem));
                        }
                        continue;
                    }

                    var readAccessContext = new PropertyAccessContext(
                        spec.ObjectIdentifier,
                        propRef.PropertyIdentifier,
                        propRef.PropertyArrayIndex,
                        BacnetConfirmedServiceChoice.ReadPropertyMultiple,
                        source);
                    var readAccessResult = await _accessInterceptor.OnReadAsync(readAccessContext).ConfigureAwait(false);
                    if (readAccessResult.Verdict != PropertyAccessVerdict.Continue)
                    {
                        if (readAccessResult.Verdict == PropertyAccessVerdict.Error && readAccessResult.Error.HasValue)
                        {
                            readResult = new BacnetReadResult(readAccessResult.Error.Value);
                            propResults.Add(new BacnetPropertyResult(propRef, readResult));
                            continue;
                        }

                        return (null, readAccessResult);
                    }

                    var propObj = obj.GetProperty(propRef.PropertyIdentifier);
                    if (propObj == null)
                    {
                        readResult = new BacnetReadResult(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty));
                    }
                    else if (!propObj.CanRead())
                    {
                        readResult = new BacnetReadResult(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ReadAccessDenied));
                    }
                    else
                    {
                        var val = propObj.GetValue();
                        if (propRef.PropertyArrayIndex.HasValue)
                        {
                            var resVal = ResolveValueWithArrayIndex(val, propRef.PropertyArrayIndex.Value, out var idxError);
                            if (idxError.HasValue)
                            {
                                readResult = new BacnetReadResult(idxError.Value);
                            }
                            else
                            {
                                readResult = new BacnetReadResult(resVal!.Value);
                            }
                        }
                        else
                        {
                            readResult = new BacnetReadResult(val);
                        }
                    }
                    propResults.Add(new BacnetPropertyResult(propRef, readResult));
                }
            }

            readAccessResults.Add(new ReadAccessResult(spec.ObjectIdentifier, propResults.ToArray()));
        }

        var ack = new BacnetConfirmedServiceAck.ReadPropertyMultiple(readAccessResults.ToArray());
        return (BacnetMessageBuilder.BuildReadPropertyMultipleAckBody(ack), null);
    }

    private async Task<bool> TryApplyAccessResultAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceChoice service,
        PropertyAccessResult result)
    {
        if (result.Verdict == PropertyAccessVerdict.Continue)
        {
            return false;
        }

        if (result.Delay.HasValue)
        {
            await Task.Delay(result.Delay.Value).ConfigureAwait(false);
        }

        switch (result.Verdict)
        {
            case PropertyAccessVerdict.Error:
                if (result.Error.HasValue)
                {
                    await SendErrorAsync(
                        sender,
                        destination,
                        invokeId,
                        service,
                        (BacnetErrorClass)result.Error.Value.ErrorClass,
                        (BacnetErrorCode)result.Error.Value.ErrorCode).ConfigureAwait(false);
                }
                break;
            case PropertyAccessVerdict.Reject:
                if (result.RejectReason.HasValue)
                {
                    await SendRejectAsync(sender, destination, invokeId, result.RejectReason.Value).ConfigureAwait(false);
                }
                break;
            case PropertyAccessVerdict.Abort:
                if (result.AbortReason.HasValue)
                {
                    await SendAbortAsync(sender, destination, invokeId, result.AbortReason.Value).ConfigureAwait(false);
                }
                break;
            case PropertyAccessVerdict.SuppressResponse:
                break;
        }

        return true;
    }

    private async Task HandleWritePropertyAsync(IBacnetSender sender, BacnetAddress destination, byte invokeId, BacnetConfirmedServiceRequest.WriteProperty request)
    {
        try
        {
            var accessContext = new PropertyAccessContext(
                request.ObjectIdentifier,
                request.PropertyIdentifier,
                request.PropertyArrayIndex,
                BacnetConfirmedServiceChoice.WriteProperty,
                destination);

            var accessResult = await _accessInterceptor.OnWriteAsync(accessContext).ConfigureAwait(false);
            if (await TryApplyAccessResultAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.WriteProperty,
                    accessResult).ConfigureAwait(false))
            {
                return;
            }

            var payload = BuildWritePropertyAckPayload(invokeId, request, out var error);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
            else if (error.HasValue)
            {
                await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.WriteProperty, (BacnetErrorClass)error.Value.ErrorClass, (BacnetErrorCode)error.Value.ErrorCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send WriteProperty ACK");
        }
    }

    private byte[]? BuildWritePropertyAckPayload(byte invokeId, BacnetConfirmedServiceRequest.WriteProperty request, out BacnetError? error)
    {
        if (!TryWritePropertyValue(
                request.ObjectIdentifier,
                request.PropertyIdentifier,
                request.PropertyArrayIndex,
                request.PropertyValue,
                request.Priority.HasValue ? (uint?)request.Priority.Value : null,
                out error))
        {
            return null;
        }

        return BacnetMessageBuilder.BuildWritePropertyAckPayload(invokeId, BacnetConfirmedServiceChoice.WriteProperty);
    }

    private bool TryWritePropertyValue(
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? arrayIndex,
        BacnetValue value,
        uint? priority,
        out BacnetError? error)
    {
        error = null;
        var obj = _database.GetObject(objectId);
        if (obj == null)
        {
            _logger.LogWarning("WriteProperty error: Object {Obj} not found.", objectId);
            error = new BacnetError((ushort)BacnetErrorClass.Object, (ushort)BacnetErrorCode.UnknownObject);
            return false;
        }

        var val = obj.GetPropertyValue(propertyId);
        if (val == null)
        {
            _logger.LogWarning("WriteProperty error: Property {Prop} not found on object {Obj}.", propertyId, objectId);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.UnknownProperty);
            return false;
        }

        if (obj.GetPropertyAccess(propertyId) == BacnetPropertyAccess.ReadOnly)
        {
            _logger.LogWarning("WriteProperty error: Property {Prop} on object {Obj} is read-only.", propertyId, objectId);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.WriteAccessDenied);
            return false;
        }

        try
        {
            if (arrayIndex.HasValue)
            {
                obj.WritePropertyAtIndex(propertyId, arrayIndex.Value, value, priority);
            }
            else
            {
                obj.WriteProperty(propertyId, value, priority);
            }
        }
        catch (BacnetPropertyWriteException ex)
        {
            _logger.LogWarning(
                "WriteProperty error: {Message} for property {Prop} on object {Obj}.",
                ex.Message,
                propertyId,
                objectId);
            error = new BacnetError((ushort)ex.ErrorClass, (ushort)ex.ErrorCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WriteProperty error: Failed to write value to property {Prop} on object {Obj}.", propertyId, objectId);
            error = new BacnetError((ushort)BacnetErrorClass.Property, (ushort)BacnetErrorCode.ValueOutOfRange);
            return false;
        }

        return true;
    }

    private async Task HandleWritePropertyMultipleAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.WritePropertyMultiple request)
    {
        if (!HasObjectManagementCapability())
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!TryApplyWritePropertyMultiple(request, out var failed, out var reference))
            {
                var payload = BacnetMessageBuilder.BuildWritePropertyMultipleErrorPayload(invokeId, failed, reference);
                if (payload != null)
                {
                    await sender.SendAsync(destination, payload);
                }
                return;
            }

            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.WritePropertyMultiple);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process WritePropertyMultiple");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.WritePropertyMultiple,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private bool TryApplyWritePropertyMultiple(
        BacnetConfirmedServiceRequest.WritePropertyMultiple request,
        out BacnetError failed,
        out BacnetObjectPropertyReference reference)
    {
        failed = default;
        reference = default;
        var specs = request.ListOfWriteAccessSpecifications.Span;
        for (int i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var properties = spec.ListOfProperties.Span;
            for (int p = 0; p < properties.Length; p++)
            {
                var property = properties[p];
                var writeValue = ToWriteValue(property);
                uint? priority = property.Priority.HasValue && property.Priority.Value != BacnetPriority.None
                    ? (uint)property.Priority.Value
                    : null;

                if (!TryWritePropertyValue(
                        spec.ObjectIdentifier,
                        property.PropertyIdentifier,
                        property.PropertyArrayIndex,
                        writeValue,
                        priority,
                        out var error))
                {
                    failed = error ?? new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.Other);
                    reference = new BacnetObjectPropertyReference(
                        spec.ObjectIdentifier,
                        property.PropertyIdentifier,
                        property.PropertyArrayIndex);
                    return false;
                }
            }
        }

        return true;
    }

    private async Task HandleAddListElementAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.AddListElement request)
    {
        if (!HasObjectManagementCapability())
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!ListElementService.TryAdd(
                    _database,
                    request.ObjectIdentifier,
                    request.PropertyIdentifier,
                    request.PropertyArrayIndex,
                    request.ListOfElements,
                    out var error))
            {
                var bacnetError = error ?? new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.Other);
                await SendErrorAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.AddListElement,
                    bacnetError.ErrorClass,
                    bacnetError.ErrorCode);
                return;
            }

            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AddListElement);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process AddListElement");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.AddListElement,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private async Task HandleRemoveListElementAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.RemoveListElement request)
    {
        if (!HasObjectManagementCapability())
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!ListElementService.TryRemove(
                    _database,
                    request.ObjectIdentifier,
                    request.PropertyIdentifier,
                    request.PropertyArrayIndex,
                    request.ListOfElements,
                    out var error))
            {
                var bacnetError = error ?? new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.Other);
                await SendErrorAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.RemoveListElement,
                    bacnetError.ErrorClass,
                    bacnetError.ErrorCode);
                return;
            }

            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.RemoveListElement);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process RemoveListElement");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.RemoveListElement,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private static BacnetValue ToWriteValue(BacnetPropertyValue propertyValue)
    {
        var values = propertyValue.Values.Span;
        if (values.Length == 1)
        {
            return values[0];
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, values.ToArray());
    }
}
