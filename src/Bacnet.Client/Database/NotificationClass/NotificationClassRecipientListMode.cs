namespace Bacnet.Client.Database.NotificationClass;

/// <summary>
/// Controls Recipient_List write semantics for Notification Class objects (Clauses 12.21 / 12.18).
/// </summary>
public enum NotificationClassRecipientListMode
{
    /// <summary>Full BACnetDestination filtering is allowed.</summary>
    WritableUnrestricted = 0,

    /// <summary>Valid Days / From-To Time / Transitions must be "always send".</summary>
    WritableAlwaysSendOnly = 1,

    /// <summary>Read-only; entries must refer to the local device (Notification Forwarder pattern).</summary>
    ReadOnlyWithForwarders = 2,

    /// <summary>Read-only with the single mandated local-broadcast default entry.</summary>
    ReadOnlyDefaultBroadcast = 3
}
