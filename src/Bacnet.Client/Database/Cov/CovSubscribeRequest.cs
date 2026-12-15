using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Normalized subscribe/cancel request for SubscribeCOV and SubscribeCOVProperty services.
/// </summary>
public readonly record struct CovSubscribeRequest(
    uint SubscriberProcessIdentifier,
    BacnetObjectId MonitoredObjectIdentifier,
    BacnetPropertyIdentifier MonitoredProperty,
    uint? PropertyArrayIndex,
    bool? IssueConfirmedNotifications,
    uint? Lifetime,
    float? CovIncrement)
{
    public bool IsCancellation =>
        !IssueConfirmedNotifications.HasValue && !Lifetime.HasValue;

    public static CovSubscribeRequest FromSubscribeCov(BacnetConfirmedServiceRequest.SubscribeCov request) =>
        new(
            request.SubscriberProcessIdentifier,
            request.MonitoredObjectIdentifier,
            BacnetPropertyIdentifier.PresentValue,
            null,
            request.IssueConfirmedNotifications,
            request.Lifetime,
            null);

    public static CovSubscribeRequest FromSubscribeCovProperty(
        BacnetConfirmedServiceRequest.SubscribeCovProperty request) =>
        new(
            request.SubscriberProcessIdentifier,
            request.MonitoredObjectIdentifier,
            request.MonitoredPropertyIdentifier.PropertyIdentifier,
            request.MonitoredPropertyIdentifier.PropertyArrayIndex,
            request.IssueConfirmedNotifications,
            request.Lifetime,
            request.CovIncrement);

    public BacnetObjectPropertyReference ToMonitoredReference() =>
        PropertyArrayIndex.HasValue
            ? new BacnetObjectPropertyReference(
                MonitoredObjectIdentifier,
                MonitoredProperty,
                PropertyArrayIndex.Value)
            : new BacnetObjectPropertyReference(MonitoredObjectIdentifier, MonitoredProperty);
}
