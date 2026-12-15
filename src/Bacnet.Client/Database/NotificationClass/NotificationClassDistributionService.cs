using System;
using System.Threading.Tasks;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.IO;
using Microsoft.Extensions.Logging;
using Bacnet.Client.Runtime;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Database.NotificationClass;

public sealed class NotificationClassDistributionService
{
    private readonly ILogger _logger;
    private readonly ConfirmedNotificationTransactionManager _confirmedTransactions;

    public NotificationClassDistributionService(
        ILogger? logger = null,
        ConfirmedNotificationTransactionManager? confirmedTransactions = null)
    {
        _logger = logger ?? NullLogger.Instance;
        _confirmedTransactions = confirmedTransactions ?? new ConfirmedNotificationTransactionManager(_logger);
    }

    public async Task DistributeAsync(
        IBacnetSender sender,
        BacnetObjectDatabase database,
        BacnetObjectId deviceId,
        BacnetObjectBase eventSource,
        BacnetEventState toState,
        Func<byte> nextInvokeId)
    {
        var device = database.GetObject(deviceId) as DeviceObject;
        if (device == null)
        {
            _logger.LogWarning(
                "Skipped event notification for {Object}: device {Device} not found in database",
                eventSource.ObjectId,
                deviceId);
            return;
        }

        int transitionSlot = NotificationClassTransitionMapper.GetTransitionSlot(toState);
        if (!IsTransitionEnabled(eventSource, transitionSlot))
        {
            _logger.LogDebug(
                "Skipped event notification for {Object}: Event_Enable blocks transition slot {Slot}",
                eventSource.ObjectId,
                transitionSlot);
            return;
        }

        uint ncRef = ReadNotificationClassReference(eventSource);
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, ncRef);
        if (database.GetObject(ncId) is not NotificationClassObject notificationClass)
        {
            _logger.LogWarning(
                "Skipped event notification for {Object}: notification-class,{Nc} not found",
                eventSource.ObjectId,
                ncRef);
            return;
        }

        var recipientListProp =
            notificationClass.GetProperty(BacnetPropertyIdentifier.RecipientList) as RecipientListProperty;
        var destinations = recipientListProp?.Value;
        if (destinations == null || destinations.Length == 0)
        {
            _logger.LogWarning(
                "Skipped event notification for {Object}: notification-class,{Nc} has an empty Recipient_List",
                eventSource.ObjectId,
                ncRef);
            return;
        }

        var context = NotificationClassEventContextBuilder.Build(eventSource, notificationClass, toState, database);
        ApplyAckRequiredToSource(eventSource, context);

        var now = device.GetCurrentDeviceDateTime();
        var timestamp = CreateTimestamp(now);
        byte npduPriority = NotificationClassNetworkPriorityMapper.MapToNpduPriority(context.Priority);
        var sentCount = 0;

        foreach (var destination in destinations)
        {
            if (!NotificationClassDestinationFilter.Matches(destination, now, context.TransitionSlot))
            {
                _logger.LogDebug(
                    "Skipped recipient processId {ProcessId} for {Object}: day/time/transition filter",
                    destination.ProcessIdentifier,
                    eventSource.ObjectId);
                continue;
            }

            if (!NotificationClassAddressResolver.TryResolve(destination.Recipient, device, out var destAddress))
            {
                var hint = destination.Recipient.Choice == BacnetRecipientChoice.Device
                    ? " — add a Device_Address_Binding on the device object or use an address recipient"
                    : string.Empty;
                _logger.LogWarning(
                    "Skipped recipient processId {ProcessId} for {Object}: could not resolve recipient {Recipient}{Hint}",
                    destination.ProcessIdentifier,
                    eventSource.ObjectId,
                    destination.Recipient,
                    hint);
                continue;
            }

            bool issueConfirmed = destination.IssueConfirmedNotifications;
            bool delivered;
            if (issueConfirmed)
            {
                byte invokeId = nextInvokeId();
                byte[]? payload = BuildConfirmedPayload(
                    invokeId,
                    destination.ProcessIdentifier,
                    deviceId,
                    eventSource.ObjectId,
                    timestamp,
                    ncRef,
                    context,
                    toState,
                    npduPriority,
                    ReadNotifyType(eventSource));

                if (payload == null)
                {
                    _logger.LogWarning(
                        "Skipped recipient processId {ProcessId} for {Object}: failed to encode notification payload",
                        destination.ProcessIdentifier,
                        eventSource.ObjectId);
                    continue;
                }

                delivered = await _confirmedTransactions.SendConfirmedAsync(
                    sender,
                    device,
                    destAddress,
                    payload,
                    invokeId,
                    BacnetConfirmedServiceChoice.ConfirmedEventNotification,
                    npduPriority);
            }
            else
            {
                byte[]? payload = BuildUnconfirmedPayload(
                    destination.ProcessIdentifier,
                    deviceId,
                    eventSource.ObjectId,
                    timestamp,
                    ncRef,
                    context,
                    toState,
                    npduPriority,
                    ReadNotifyType(eventSource));

                if (payload == null)
                {
                    _logger.LogWarning(
                        "Skipped recipient processId {ProcessId} for {Object}: failed to encode notification payload",
                        destination.ProcessIdentifier,
                        eventSource.ObjectId);
                    continue;
                }

                await sender.SendAsync(destAddress, payload, new BacnetSendOptions { Priority = npduPriority });
                delivered = true;
            }

            if (!delivered)
            {
                _logger.LogWarning(
                    "Confirmed event notification for {Object} to {Destination} was not acknowledged",
                    eventSource.ObjectId,
                    destAddress);
                continue;
            }

            sentCount++;
            _logger.LogInformation(
                "Sent {Service} event notification for {Object} to {Destination} (processId {ProcessId})",
                issueConfirmed ? "confirmed" : "unconfirmed",
                eventSource.ObjectId,
                destAddress,
                destination.ProcessIdentifier);
        }

        if (sentCount == 0)
        {
            _logger.LogWarning(
                "Event notification for {Object} to state {State} matched no deliverable recipients on notification-class,{Nc}",
                eventSource.ObjectId,
                toState,
                ncRef);
        }
    }

    public async Task DistributeBufferReadyAsync(
        IBacnetSender sender,
        BacnetObjectDatabase database,
        BacnetObjectId deviceId,
        BacnetObjectBase eventSource,
        uint notificationThreshold,
        uint previousNotificationCount,
        Func<byte> nextInvokeId)
    {
        var toState = BacnetEventState.Offnormal;
        var device = database.GetObject(deviceId) as DeviceObject;
        if (device == null)
        {
            _logger.LogWarning(
                "Skipped BUFFER_READY notification for {Object}: device {Device} not found in database",
                eventSource.ObjectId,
                deviceId);
            return;
        }

        int transitionSlot = NotificationClassTransitionMapper.GetTransitionSlot(toState);
        if (!IsTransitionEnabled(eventSource, transitionSlot))
        {
            _logger.LogDebug(
                "Skipped BUFFER_READY notification for {Object}: Event_Enable blocks transition slot {Slot}",
                eventSource.ObjectId,
                transitionSlot);
            return;
        }

        uint ncRef = ReadNotificationClassReference(eventSource);
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, ncRef);
        if (database.GetObject(ncId) is not NotificationClassObject notificationClass)
        {
            _logger.LogWarning(
                "Skipped BUFFER_READY notification for {Object}: notification-class,{Nc} not found",
                eventSource.ObjectId,
                ncRef);
            return;
        }

        var recipientListProp =
            notificationClass.GetProperty(BacnetPropertyIdentifier.RecipientList) as RecipientListProperty;
        var destinations = recipientListProp?.Value;
        if (destinations == null || destinations.Length == 0)
        {
            _logger.LogWarning(
                "Skipped BUFFER_READY notification for {Object}: notification-class,{Nc} has an empty Recipient_List",
                eventSource.ObjectId,
                ncRef);
            return;
        }

        var context = NotificationClassEventContextBuilder.BuildBufferReady(
            eventSource,
            notificationClass,
            notificationThreshold,
            previousNotificationCount);
        ApplyAckRequiredToSource(eventSource, context);

        var now = device.GetCurrentDeviceDateTime();
        var timestamp = CreateTimestamp(now);
        byte npduPriority = NotificationClassNetworkPriorityMapper.MapToNpduPriority(context.Priority);
        var notifyType = ReadNotifyType(eventSource);
        var sentCount = 0;

        foreach (var destination in destinations)
        {
            if (!NotificationClassDestinationFilter.Matches(destination, now, context.TransitionSlot))
                continue;

            if (!NotificationClassAddressResolver.TryResolve(destination.Recipient, device, out var destAddress))
                continue;

            bool issueConfirmed = destination.IssueConfirmedNotifications;
            bool delivered;
            if (issueConfirmed)
            {
                byte invokeId = nextInvokeId();
                byte[]? payload = BuildConfirmedPayload(
                    invokeId,
                    destination.ProcessIdentifier,
                    deviceId,
                    eventSource.ObjectId,
                    timestamp,
                    ncRef,
                    context,
                    toState,
                    npduPriority,
                    notifyType);

                if (payload == null)
                    continue;

                delivered = await _confirmedTransactions.SendConfirmedAsync(
                    sender,
                    device,
                    destAddress,
                    payload,
                    invokeId,
                    BacnetConfirmedServiceChoice.ConfirmedEventNotification,
                    npduPriority);
            }
            else
            {
                byte[]? payload = BuildUnconfirmedPayload(
                    destination.ProcessIdentifier,
                    deviceId,
                    eventSource.ObjectId,
                    timestamp,
                    ncRef,
                    context,
                    toState,
                    npduPriority,
                    notifyType);

                if (payload == null)
                    continue;

                await sender.SendAsync(destAddress, payload, new BacnetSendOptions { Priority = npduPriority });
                delivered = true;
            }

            if (delivered)
                sentCount++;
        }

        if (sentCount == 0)
        {
            _logger.LogWarning(
                "BUFFER_READY notification for {Object} matched no deliverable recipients on notification-class,{Nc}",
                eventSource.ObjectId,
                ncRef);
        }
    }

    private static bool IsTransitionEnabled(BacnetObjectBase source, int transitionSlot)
    {
        if (source.GetProperty(BacnetPropertyIdentifier.EventEnable) is not EventEnableProperty eventEnable)
            return true;

        return transitionSlot switch
        {
            0 => eventEnable.ToOffNormal,
            1 => eventEnable.ToFault,
            2 => eventEnable.ToNormal,
            _ => true
        };
    }

    private static void ApplyAckRequiredToSource(BacnetObjectBase eventSource, NotificationClassEventContext context)
    {
        if (eventSource.GetProperty(BacnetPropertyIdentifier.AckedTransitions) is not AckedTransitionsProperty ackProp)
            return;

        if (context.AckRequired)
            ackProp.SetUnacknowledged(context.TransitionSlot);
        else
            ackProp.SetAcknowledged(context.TransitionSlot);

        eventSource.SetProperty(BacnetPropertyIdentifier.AckedTransitions, ackProp.GetValue());
    }

    private static uint ReadNotificationClassReference(BacnetObjectBase eventSource)
    {
        var ncRefProp = eventSource.GetProperty(BacnetPropertyIdentifier.NotificationClass);
        if (ncRefProp == null)
            return 1;

        try
        {
            return Convert.ToUInt32(ncRefProp.GetValue().RawValue);
        }
        catch
        {
            return 1;
        }
    }

    private static BacnetNotifyType ReadNotifyType(BacnetObjectBase eventSource)
    {
        if (eventSource.GetProperty(BacnetPropertyIdentifier.NotifyType) is NotifyTypeProperty notifyType)
            return notifyType.Value;

        return BacnetNotifyType.Alarm;
    }

    private static BacnetTimeStamp CreateTimestamp(DateTime now) =>
        new(new BacnetDateTime(
            BacnetDate.FromDateTime(now),
            new BacnetTime(
                (byte)now.Hour,
                (byte)now.Minute,
                (byte)now.Second,
                (byte)(now.Millisecond / 10))));

    private static byte[]? BuildConfirmedPayload(
        byte invokeId,
        uint processId,
        BacnetObjectId deviceId,
        BacnetObjectId eventObjectId,
        BacnetTimeStamp timestamp,
        uint notificationClass,
        NotificationClassEventContext context,
        BacnetEventState toState,
        byte npduPriority,
        BacnetNotifyType notifyType)
    {
        var request = new BacnetConfirmedServiceRequest.ConfirmedEventNotification(
            processId,
            deviceId,
            eventObjectId,
            timestamp,
            notificationClass,
            context.Priority,
            context.EventType,
            notifyType,
            toState,
            messageText: context.MessageText,
            ackRequired: context.AckRequired,
            fromState: null,
            eventValues: context.EventValues);

        return BacnetMessageBuilder.BuildConfirmedEventNotificationPayload(invokeId, request);
    }

    private static byte[]? BuildUnconfirmedPayload(
        uint processId,
        BacnetObjectId deviceId,
        BacnetObjectId eventObjectId,
        BacnetTimeStamp timestamp,
        uint notificationClass,
        NotificationClassEventContext context,
        BacnetEventState toState,
        byte npduPriority,
        BacnetNotifyType notifyType)
    {
        var request = new BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification(
            processId,
            deviceId,
            eventObjectId,
            timestamp,
            notificationClass,
            context.Priority,
            context.EventType,
            notifyType,
            toState,
            messageText: context.MessageText,
            ackRequired: context.AckRequired,
            fromState: null,
            eventValues: context.EventValues);

        return BacnetMessageBuilder.BuildUnconfirmedEventNotificationPayload(request);
    }
}
