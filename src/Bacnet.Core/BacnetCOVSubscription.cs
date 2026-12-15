using System;

namespace Bacnet.Core;

/// <summary>
/// Represents an active Change of Value (COV) Subscription on a BACnet device.
/// Defined in ASHRAE 135-2020 Clause 12.11.38.
/// </summary>
public class BacnetCOVSubscription
{
    /// <summary>
    /// Identifies the process within the client that receives notifications.
    /// </summary>
    public uint SubscriberProcessIdentifier { get; }

    /// <summary>
    /// The recipient address or device ID to send notifications to.
    /// </summary>
    public BacnetRecipient Recipient { get; }

    /// <summary>
    /// The reference to the property being monitored.
    /// </summary>
    public BacnetObjectPropertyReference MonitoredPropertyReference { get; }

    /// <summary>
    /// True if the client requests Confirmed COV Notifications, false for Unconfirmed.
    /// </summary>
    public bool IssueConfirmedNotifications { get; }

    /// <summary>
    /// The remaining subscription lifetime in seconds.
    /// </summary>
    public uint TimeRemaining { get; set; }

    /// <summary>
    /// Optional COV increment. If null, the device's default or internal detection is used.
    /// </summary>
    public float? CovIncrement { get; }

    /// <summary>
    /// Initializes a new BACnet COV Subscription.
    /// </summary>
    public BacnetCOVSubscription(
        uint subscriberProcessIdentifier,
        BacnetRecipient recipient,
        BacnetObjectPropertyReference monitoredPropertyReference,
        bool issueConfirmedNotifications,
        uint timeRemaining,
        float? covIncrement = null)
    {
        SubscriberProcessIdentifier = subscriberProcessIdentifier;
        Recipient = recipient;
        MonitoredPropertyReference = monitoredPropertyReference;
        IssueConfirmedNotifications = issueConfirmedNotifications;
        TimeRemaining = timeRemaining;
        CovIncrement = covIncrement;
    }
}
