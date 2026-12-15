namespace Bacnet.Client.Database.NotificationClass;

/// <summary>
/// Maps Notification Class event-notification priority (0-255) to NPDU priority per Table 13-6.
/// </summary>
public static class NotificationClassNetworkPriorityMapper
{
    public static byte MapToNpduPriority(byte notificationPriority) =>
        notificationPriority switch
        {
            <= 3 => 3,   // Life Safety
            <= 7 => 2,   // Critical Equipment
            <= 15 => 1,  // Urgent
            _ => 0       // Normal
        };
}
