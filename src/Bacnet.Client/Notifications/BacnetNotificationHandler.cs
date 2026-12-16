using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.Client;

/// <summary>A COV notification (Clause 13.6, 13.7).</summary>
/// <param name="Source">The address it came from.</param>
/// <param name="Confirmed">True for ConfirmedCOVNotification (already acknowledged by the handler).</param>
/// <param name="ProcessId">The subscriber process identifier.</param>
/// <param name="InitiatingDevice">The device that sent it.</param>
/// <param name="MonitoredObject">The object whose value changed.</param>
/// <param name="TimeRemaining">Seconds left on the subscription (0 for an indefinite one).</param>
/// <param name="Values">The reported property values.</param>
public sealed record BacnetCovNotification(
    BacnetAddress Source,
    bool Confirmed,
    uint ProcessId,
    BacnetObjectId InitiatingDevice,
    BacnetObjectId MonitoredObject,
    uint TimeRemaining,
    IReadOnlyList<BacnetPropertyValue> Values);

/// <summary>An event notification (Clause 13.8, 13.9).</summary>
public sealed record BacnetEventNotification(
    BacnetAddress Source,
    bool Confirmed,
    uint ProcessIdentifier,
    BacnetObjectId InitiatingDevice,
    BacnetObjectId EventObject,
    BacnetTimeStamp Timestamp,
    uint NotificationClass,
    byte Priority,
    BacnetEventType EventType,
    string? MessageText,
    BacnetNotifyType NotifyType,
    bool? AckRequired,
    BacnetEventState? FromState,
    BacnetEventState ToState,
    BacnetNotificationParameters? EventValues);

/// <summary>
/// Receives COV and event notifications for a client (S1). Confirmed notifications are answered
/// with a Simple-ACK here, so <see cref="Attach"/> makes this handler their only owner on the node.
/// </summary>
public sealed class BacnetNotificationHandler : IBacnetServiceHandler
{
    /// <inheritdoc />
    public string Name => "Notifications";

    /// <summary>A COV notification arrived.</summary>
    public event EventHandler<BacnetCovNotification>? CovNotificationReceived;

    /// <summary>An event notification arrived.</summary>
    public event EventHandler<BacnetEventNotification>? EventNotificationReceived;

    /// <summary>Registers the handler on a node as the owner of ConfirmedCOVNotification and ConfirmedEventNotification.</summary>
    public void Attach(BacnetNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        node.RegisterConfirmedServiceHandler(BacnetConfirmedServiceChoice.ConfirmedCovNotification, this);
        node.RegisterConfirmedServiceHandler(BacnetConfirmedServiceChoice.ConfirmedEventNotification, this);
    }

    /// <inheritdoc />
    public async Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
    {
        if (pduType == BacnetPduType.UnconfirmedRequest && apdu.Length >= 2)
        {
            var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
            var reader = new BacnetReader(apdu.Span[2..]);
            if (choice == BacnetUnconfirmedServiceChoice.UnconfirmedCovNotification
                && CovNotificationCodec.TryDecodeUnconfirmed(ref reader, out var process, out var device, out var obj, out var remaining, out var values))
            {
                CovNotificationReceived?.Invoke(this, new BacnetCovNotification(source, false, process, device, obj, remaining, values));
                return true;
            }
            if (choice == BacnetUnconfirmedServiceChoice.UnconfirmedEventNotification
                && EventNotificationCodec.TryDecodeUnconfirmed(ref reader, out var n) && n != null)
            {
                EventNotificationReceived?.Invoke(this, new BacnetEventNotification(source, false, n.ProcessIdentifier, n.InitiatingDeviceIdentifier,
                    n.EventObjectIdentifier, n.Timestamp, n.NotificationClass, n.Priority, n.EventType, n.MessageText, n.NotifyType,
                    n.AckRequired, n.FromState, n.ToState, n.EventValues));
                return true;
            }
            return false;
        }
        if (pduType != BacnetPduType.ConfirmedRequest
            || !BacnetApduCodec.TryDecodeConfirmedRequestHeader(apdu.Span, out var invokeId, out _, out _, out var service, out var consumed, out _, out _, out _))
        {
            return false;
        }
        var body = new BacnetReader(apdu.Span[consumed..]);
        if (service == BacnetConfirmedServiceChoice.ConfirmedCovNotification
            && CovNotificationCodec.TryDecodeConfirmed(ref body, out var cProcess, out var cDevice, out var cObj, out var cRemaining, out var cValues))
        {
            await AcknowledgeAsync(sender, source, invokeId, service).ConfigureAwait(false);
            CovNotificationReceived?.Invoke(this, new BacnetCovNotification(source, true, cProcess, cDevice, cObj, cRemaining, cValues));
            return true;
        }
        if (service == BacnetConfirmedServiceChoice.ConfirmedEventNotification
            && EventNotificationCodec.TryDecodeConfirmed(ref body, out var e) && e != null)
        {
            await AcknowledgeAsync(sender, source, invokeId, service).ConfigureAwait(false);
            EventNotificationReceived?.Invoke(this, new BacnetEventNotification(source, true, e.ProcessIdentifier, e.InitiatingDeviceIdentifier,
                e.EventObjectIdentifier, e.Timestamp, e.NotificationClass, e.Priority, e.EventType, e.MessageText, e.NotifyType,
                e.AckRequired, e.FromState, e.ToState, e.EventValues));
            return true;
        }
        return false;
    }

    private static async Task AcknowledgeAsync(IBacnetSender sender, BacnetAddress source, byte invokeId, BacnetConfirmedServiceChoice service)
    {
        if (BacnetMessageBuilder.BuildWritePropertyAckPayload(invokeId, service) is { } ack)
        {
            await sender.SendAsync(source, ack).ConfigureAwait(false);
        }
    }
}