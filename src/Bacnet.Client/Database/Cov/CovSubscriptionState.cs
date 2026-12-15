using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Runtime state for an active COV subscription, including last-reported values used for increment filtering.
/// </summary>
public sealed class CovSubscriptionState
{
    public CovSubscriptionState(BacnetCOVSubscription subscription)
    {
        Subscription = subscription;
    }

    public BacnetCOVSubscription Subscription { get; }

    public BacnetPropertyIdentifier MonitoredProperty =>
        Subscription.MonitoredPropertyReference.PropertyIdentifier;

    public uint? MonitoredArrayIndex =>
        Subscription.MonitoredPropertyReference.PropertyArrayIndex;

    public float? LastReportedNumericValue { get; set; }

    public object? LastReportedDiscreteValue { get; set; }

    public BacnetBitString? LastReportedStatusFlags { get; set; }
}
