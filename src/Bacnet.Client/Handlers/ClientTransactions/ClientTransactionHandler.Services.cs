using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
namespace Bacnet.Client;
/// <summary>Confirmed services (Clauses 13-16). Each returns how the request ended; see <see cref="BacnetResponseStatus"/>.</summary>
public partial class ClientTransactionHandler
{
    // ===== Object access =====

    /// <summary>ReadProperty (Clause 15.5). Returns the decoded property value (an array element when <paramref name="index"/> is set).</summary>
    public async Task<BacnetResponse<BacnetValue>> ReadPropertyAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        uint? index = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.ReadProperty,
            (ref BacnetWriter w) => ReadProperty.TryEncode(ref w, new BacnetConfirmedServiceRequest.ReadProperty(objectId, propertyId, index)),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.ReadProperty? ack) => ReadPropertyAck.TryDecode(ref r, out ack),
            options, cancellationToken).ConfigureAwait(false);
        return response.IsOk ? BacnetResponse<BacnetValue>.Ok(response.Value!.PropertyValue) : response.As<BacnetValue>();
    }

    /// <summary>
    /// ReadPropertyMultiple (Clause 15.7) for any number of objects. Each property in the result
    /// carries its value or its own error class and code.
    /// </summary>
    public async Task<BacnetResponse<IReadOnlyList<ReadAccessResult>>> ReadPropertyMultipleAsync(
        BacnetDevice device,
        IReadOnlyList<ReadAccessSpecification> specifications,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specifications);
        if (specifications.Count == 0)
        {
            throw new ArgumentException("At least one read access specification is required.", nameof(specifications));
        }
        var request = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(specifications.ToArray());
        var response = await SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.ReadPropertyMultiple,
            (ref BacnetWriter w) => ReadPropertyMultiple.TryEncode(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.ReadPropertyMultiple? ack) => ReadPropertyMultipleAck.TryDecode(ref r, out ack),
            options, cancellationToken).ConfigureAwait(false);
        return response.IsOk
            ? BacnetResponse<IReadOnlyList<ReadAccessResult>>.Ok(response.Value!.ListOfReadAccessResults.ToArray())
            : response.As<IReadOnlyList<ReadAccessResult>>();
    }

    /// <summary>ReadPropertyMultiple for some properties of one object.</summary>
    public Task<BacnetResponse<IReadOnlyList<ReadAccessResult>>> ReadPropertyMultipleAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        IReadOnlyList<BacnetPropertyIdentifier> properties,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        ReadPropertyMultipleAsync(
            device,
            new[] { new ReadAccessSpecification(objectId, properties.Select(p => new BacnetPropertyReference(p)).ToArray()) },
            options,
            cancellationToken);

    /// <summary>
    /// WriteProperty (Clause 15.9). Write <see cref="BacnetValue.Null"/> with a
    /// <paramref name="priority"/> to relinquish that priority of a commandable property.
    /// </summary>
    public Task<BacnetResponse> WritePropertyAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        BacnetValue value,
        uint? arrayIndex = null,
        BacnetPriority? priority = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.WriteProperty(objectId, propertyId, value, arrayIndex, priority);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.WriteProperty,
            (ref BacnetWriter w) => WriteProperty.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>WritePropertyMultiple (Clause 15.10).</summary>
    public Task<BacnetResponse> WritePropertyMultipleAsync(
        BacnetDevice device,
        IReadOnlyList<WriteAccessSpecification> specifications,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.WritePropertyMultiple(specifications.ToArray());
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.WritePropertyMultiple,
            (ref BacnetWriter w) => WritePropertyMultiple.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>AddListElement (Clause 15.1).</summary>
    public Task<BacnetResponse> AddListElementAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        BacnetValue[] listOfElements,
        uint? arrayIndex = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.AddListElement(objectId, propertyId, listOfElements, arrayIndex);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.AddListElement,
            (ref BacnetWriter w) => AddListElementCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>RemoveListElement (Clause 15.2).</summary>
    public Task<BacnetResponse> RemoveListElementAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        BacnetValue[] listOfElements,
        uint? arrayIndex = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.RemoveListElement(objectId, propertyId, listOfElements, arrayIndex);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.RemoveListElement,
            (ref BacnetWriter w) => RemoveListElementCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>CreateObject (Clause 15.3). Returns the identifier of the new object.</summary>
    public async Task<BacnetResponse<BacnetObjectId>> CreateObjectAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier specifier,
        BacnetPropertyValue[]? listOfInitialValues = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.CreateObject(specifier, listOfInitialValues);
        var response = await SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.CreateObject,
            (ref BacnetWriter w) => CreateObjectCodec.TryEncode(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.CreateObject? ack) => CreateObjectAck.TryDecode(ref r, out ack),
            options, cancellationToken).ConfigureAwait(false);
        return response.IsOk ? BacnetResponse<BacnetObjectId>.Ok(response.Value!.ObjectIdentifier) : response.As<BacnetObjectId>();
    }

    /// <summary>DeleteObject (Clause 15.4).</summary>
    public Task<BacnetResponse> DeleteObjectAsync(BacnetDevice device, BacnetObjectId objectId, BacnetRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.DeleteObject(objectId);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.DeleteObject,
            (ref BacnetWriter w) => DeleteObjectCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>ReadRange (Clause 15.8).</summary>
    public Task<BacnetResponse<BacnetConfirmedServiceAck.ReadRange>> ReadRangeAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.ReadRange request,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.ReadRange,
            (ref BacnetWriter w) => IO.Codecs.ReadRange.TryEncode(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.ReadRange? ack) => { var ok = ReadRangeAck.TryDecode(ref r, out var decoded); ack = ok ? decoded : null; return ok; },
            options, cancellationToken);

    // ===== COV =====

    /// <summary>
    /// SubscribeCOV (Clause 13.14). <paramref name="lifetimeSeconds"/> null subscribes without a
    /// lifetime (indefinitely). Use <see cref="CancelCovSubscriptionAsync"/> to cancel.
    /// </summary>
    public Task<BacnetResponse> SubscribeCovAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        uint processId,
        uint? lifetimeSeconds,
        bool confirmedNotifications = false,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCov(processId, objectId, confirmedNotifications, lifetimeSeconds);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.SubscribeCov,
            (ref BacnetWriter w) => SubscribeCovCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>Cancels a SubscribeCOV subscription (both optional parameters omitted, Clause 13.14.1.1.2).</summary>
    public Task<BacnetResponse> CancelCovSubscriptionAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        uint processId,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCov(processId, objectId);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.SubscribeCov,
            (ref BacnetWriter w) => SubscribeCovCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>SubscribeCOVProperty (Clause 13.15) for one property, with an optional COV increment.</summary>
    public Task<BacnetResponse> SubscribeCovPropertyAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyReference property,
        uint processId,
        uint? lifetimeSeconds,
        bool confirmedNotifications = false,
        float? covIncrement = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(processId, objectId, property, confirmedNotifications, lifetimeSeconds, covIncrement);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.SubscribeCovProperty,
            (ref BacnetWriter w) => SubscribeCovPropertyCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>Cancels a SubscribeCOVProperty subscription.</summary>
    public Task<BacnetResponse> CancelCovPropertySubscriptionAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        BacnetPropertyReference property,
        uint processId,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(processId, objectId, property);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.SubscribeCovProperty,
            (ref BacnetWriter w) => SubscribeCovPropertyCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    // ===== Remote device management =====

    /// <summary>DeviceCommunicationControl (Clause 16.1). The password has at most 20 characters.</summary>
    public Task<BacnetResponse> DeviceCommunicationControlAsync(
        BacnetDevice device,
        BacnetEnableDisableChoice enableDisable,
        ushort? timeDuration = null,
        string? password = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(password);
        var request = new BacnetConfirmedServiceRequest.DeviceCommunicationControl(enableDisable, timeDuration, string.IsNullOrEmpty(password) ? null : password);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.DeviceCommunicationControl,
            (ref BacnetWriter w) => DeviceCommunicationControlCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>ReinitializeDevice (Clause 16.4). The password has at most 20 characters.</summary>
    public Task<BacnetResponse> ReinitializeDeviceAsync(
        BacnetDevice device,
        BacnetReinitializedState state,
        string? password = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(password);
        var request = new BacnetConfirmedServiceRequest.ReinitializeDevice(state, string.IsNullOrEmpty(password) ? null : password);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.ReinitializeDevice,
            (ref BacnetWriter w) => ReinitializeDeviceCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    /// <summary>ConfirmedTextMessage (Clause 16.5).</summary>
    public Task<BacnetResponse> ConfirmedTextMessageAsync(
        BacnetDevice device,
        BacnetObjectId textMessageSourceDevice,
        string message,
        BacnetMessagePriority messagePriority = BacnetMessagePriority.Normal,
        BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice? messageClass = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(textMessageSourceDevice, messagePriority, message, messageClass);
        return SendSimpleAsync(device, BacnetConfirmedServiceChoice.ConfirmedTextMessage,
            (ref BacnetWriter w) => TextMessageCodec.TryEncode(ref w, request), options, cancellationToken);
    }

    // ===== Files =====

    /// <summary>AtomicReadFile (Clause 14.1), stream or record access.</summary>
    public Task<BacnetResponse<BacnetConfirmedServiceAck.AtomicReadFile>> AtomicReadFileAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.AtomicReadFile request,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.AtomicReadFile,
            (ref BacnetWriter w) => AtomicReadFileCodec.TryEncodeRequest(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.AtomicReadFile? ack) => AtomicReadFileCodec.TryDecodeAck(ref r, out ack),
            options, cancellationToken);

    /// <summary>AtomicWriteFile (Clause 14.2), stream or record access. The request must fit in one APDU.</summary>
    public Task<BacnetResponse<BacnetConfirmedServiceAck.AtomicWriteFile>> AtomicWriteFileAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.AtomicWriteFile request,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.AtomicWriteFile,
            (ref BacnetWriter w) => AtomicWriteFileCodec.TryEncodeRequest(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.AtomicWriteFile? ack) => AtomicWriteFileCodec.TryDecodeAck(ref r, out ack),
            options, cancellationToken);

    // ===== Alarms and events =====

    /// <summary>GetEventInformation (Clause 13.12); pass the last object of the previous page while MoreEvents is set.</summary>
    public Task<BacnetResponse<BacnetConfirmedServiceAck.GetEventInformation>> GetEventInformationAsync(
        BacnetDevice device,
        BacnetObjectId? lastReceived = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = new BacnetConfirmedServiceRequest.GetEventInformation(lastReceived);
        return SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.GetEventInformation,
            (ref BacnetWriter w) => AlarmAndEventClientCodec.TryEncodeGetEventInformation(ref w, request),
            (ref BacnetReader r, out BacnetConfirmedServiceAck.GetEventInformation? ack) => AlarmAndEventClientCodec.TryDecodeGetEventInformationAck(ref r, out ack),
            options, cancellationToken);
    }

    /// <summary>GetAlarmSummary (Clause 13.10, deprecated but still common on older devices).</summary>
    public Task<BacnetResponse<BacnetConfirmedServiceAck.GetAlarmSummary>> GetAlarmSummaryAsync(
        BacnetDevice device,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        SendAndDecodeAsync(device, BacnetConfirmedServiceChoice.GetAlarmSummary,
            (ref BacnetWriter _) => true,
            (ref BacnetReader r, out BacnetConfirmedServiceAck.GetAlarmSummary? ack) => AlarmAndEventClientCodec.TryDecodeGetAlarmSummaryAck(ref r, out ack),
            options, cancellationToken);

    /// <summary>AcknowledgeAlarm (Clause 13.5).</summary>
    public Task<BacnetResponse> AcknowledgeAlarmAsync(
        BacnetDevice device,
        BacnetConfirmedServiceRequest.AcknowledgeAlarm request,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        SendSimpleAsync(device, BacnetConfirmedServiceChoice.AcknowledgeAlarm,
            (ref BacnetWriter w) => AlarmAndEventClientCodec.TryEncodeAcknowledgeAlarm(ref w, request), options, cancellationToken);

    private static void ValidatePassword(string? password)
    {
        if (password is { Length: > 20 })
        {
            throw new ArgumentException("A BACnet password has at most 20 characters.", nameof(password));
        }
    }
}