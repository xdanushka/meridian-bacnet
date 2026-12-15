using Bacnet.Core;
using Bacnet.IO;
using Bacnet.Client.Runtime;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Server-side COV orchestration: subscriptions, change detection, and notification delivery.
/// </summary>
public sealed class CovServerService
{
    private readonly ILogger _logger;
    private readonly CovChangeEvaluator _changeEvaluator;
    private readonly CovNotificationValuesBuilder _valuesBuilder;
    private readonly CovRecipientAddressResolver _addressResolver;
    private readonly ConfirmedNotificationTransactionManager _confirmedTransactions;

    public CovServerService(
        ILogger? logger = null,
        ConfirmedNotificationTransactionManager? confirmedTransactions = null)
    {
        _logger = logger ?? NullLogger.Instance;
        _changeEvaluator = new CovChangeEvaluator();
        _valuesBuilder = new CovNotificationValuesBuilder();
        _addressResolver = new CovRecipientAddressResolver();
        _confirmedTransactions = confirmedTransactions ?? new ConfirmedNotificationTransactionManager(_logger);
    }

    public CovSubscribeResult ProcessSubscribe(
        DeviceObject device,
        CovSubscribeRequest request,
        BacnetAddress subscriberAddress)
    {
        var registry = device.GetCovSubscriptionRegistry();
        if (registry is not { IsAvailable: true })
        {
            return CovSubscribeResult.Error(
                BacnetErrorClass.Services,
                BacnetErrorCode.ServiceRequestDenied);
        }

        var monitoredReference = request.ToMonitoredReference();
        var recipient = new BacnetRecipient(subscriberAddress);

        if (request.IsCancellation)
        {
            registry.Cancel(
                request.SubscriberProcessIdentifier,
                recipient,
                monitoredReference);
            return CovSubscribeResult.Cancelled;
        }

        var monitoredObj = device.DatabaseRef.GetObject(request.MonitoredObjectIdentifier);
        if (monitoredObj == null)
        {
            return CovSubscribeResult.Error(
                BacnetErrorClass.Object,
                BacnetErrorCode.UnknownObject);
        }

        if (request.PropertyArrayIndex.HasValue)
        {
            return CovSubscribeResult.Error(
                BacnetErrorClass.Property,
                BacnetErrorCode.PropertyIsNotAnArray);
        }

        if (request.MonitoredProperty == BacnetPropertyIdentifier.PresentValue)
        {
            if (!CovReportingRules.SupportsSubscribeCov(monitoredObj))
            {
                return CovSubscribeResult.Error(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.UnknownProperty);
            }
        }
        else if (!CovReportingRules.PropertyExists(
                     monitoredObj,
                     request.MonitoredProperty,
                     request.PropertyArrayIndex))
        {
            return CovSubscribeResult.Error(
                BacnetErrorClass.Property,
                BacnetErrorCode.UnknownProperty);
        }

        bool issueConfirmed = request.IssueConfirmedNotifications ?? false;
        uint lifetime = request.Lifetime ?? 0;

        var subscription = new BacnetCOVSubscription(
            request.SubscriberProcessIdentifier,
            recipient,
            monitoredReference,
            issueConfirmed,
            lifetime,
            request.CovIncrement);

        registry.AddOrUpdate(subscription);

        var state = registry
            .GetActiveStates()
            .First(s => MatchesSubscription(s, subscription));

        return CovSubscribeResult.Success(state);
    }

    public Task SendInitialNotificationAsync(
        DeviceObject device,
        BacnetObjectId deviceId,
        CovSubscriptionState state,
        BacnetObjectBase monitoredObj,
        IBacnetSender sender,
        BacnetAddress destination,
        Func<byte> nextInvokeId)
    {
        return SendNotificationAsync(device, deviceId, state, monitoredObj, sender, destination, nextInvokeId);
    }

    public Task HandlePropertyChangedAsync(
        DeviceObject device,
        BacnetObjectId deviceId,
        BacnetObjectBase obj,
        BacnetPropertyIdentifier propertyId,
        BacnetValue value,
        IBacnetSender sender,
        Func<byte> nextInvokeId)
    {
        var registry = device.GetCovSubscriptionRegistry();
        if (registry is not { IsAvailable: true })
            return Task.CompletedTask;

        var notifications = new List<Task>();
        foreach (var state in registry.GetActiveStates())
        {
            if (state.Subscription.MonitoredPropertyReference.ObjectIdentifier != obj.ObjectId)
                continue;

            if (!_changeEvaluator.ShouldNotify(state, obj, propertyId, value))
                continue;

            var destination = _addressResolver.Resolve(device, state.Subscription.Recipient);
            if (!destination.HasValue)
            {
                _logger.LogWarning(
                    "Skipped COV notification for {Object}: recipient {Recipient} is not reachable",
                    obj.ObjectId,
                    state.Subscription.Recipient);
                continue;
            }

            notifications.Add(SendNotificationAsync(
                device,
                deviceId,
                state,
                obj,
                sender,
                destination.Value,
                nextInvokeId));
        }

        return notifications.Count == 0 ? Task.CompletedTask : Task.WhenAll(notifications);
    }

    private async Task SendNotificationAsync(
        DeviceObject device,
        BacnetObjectId deviceId,
        CovSubscriptionState state,
        BacnetObjectBase monitoredObj,
        IBacnetSender sender,
        BacnetAddress destination,
        Func<byte> nextInvokeId)
    {
        try
        {
            var values = _valuesBuilder.Build(monitoredObj, state.MonitoredProperty);
            if (values.Length == 0)
                return;

            bool issueConfirmed = state.Subscription.IssueConfirmedNotifications;
            bool delivered;
            if (issueConfirmed)
            {
                byte invokeId = nextInvokeId();
                byte[]? payload = BacnetMessageBuilder.BuildConfirmedCovNotificationPayload(
                    invokeId,
                    state.Subscription.SubscriberProcessIdentifier,
                    deviceId,
                    state.Subscription.MonitoredPropertyReference.ObjectIdentifier,
                    state.Subscription.TimeRemaining,
                    values);

                if (payload == null)
                    return;

                delivered = await _confirmedTransactions.SendConfirmedAsync(
                    sender,
                    device,
                    destination,
                    payload,
                    invokeId,
                    BacnetConfirmedServiceChoice.ConfirmedCovNotification);
            }
            else
            {
                byte[]? payload = BacnetMessageBuilder.BuildUnconfirmedCovNotificationPayload(
                    state.Subscription.SubscriberProcessIdentifier,
                    deviceId,
                    state.Subscription.MonitoredPropertyReference.ObjectIdentifier,
                    state.Subscription.TimeRemaining,
                    values);

                if (payload == null)
                    return;

                await sender.SendAsync(destination, payload);
                delivered = true;
            }

            if (!delivered)
            {
                _logger.LogWarning(
                    "Confirmed COV notification for {Object} to {Destination} was not acknowledged",
                    monitoredObj.ObjectId,
                    destination);
                return;
            }

            _logger.LogInformation(
                "Sent {Service} COV notification for {Object} to {Destination} (processId {ProcessId})",
                issueConfirmed ? "confirmed" : "unconfirmed",
                monitoredObj.ObjectId,
                destination,
                state.Subscription.SubscriberProcessIdentifier);

            _changeEvaluator.RecordNotificationSent(state, monitoredObj);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send COV notification to {Destination}", destination);
        }
    }

    private static bool MatchesSubscription(CovSubscriptionState state, BacnetCOVSubscription subscription)
    {
        var left = state.Subscription;
        return left.SubscriberProcessIdentifier == subscription.SubscriberProcessIdentifier &&
               left.Recipient == subscription.Recipient &&
               left.MonitoredPropertyReference == subscription.MonitoredPropertyReference;
    }
}
