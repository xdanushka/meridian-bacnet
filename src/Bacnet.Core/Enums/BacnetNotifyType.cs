namespace Bacnet.Core;


/// <summary>
/// Defines the purpose of a notification message.
/// </summary>
public enum BacnetNotifyType : byte
{
    /// <summary>An urgent notification requiring attention (often latched).</summary>
    Alarm = 0,

    /// <summary>A standard notification of a state change or threshold crossing.</summary>
    Event = 1,

    /// <summary>A notification sent to confirm that an alarm has been acknowledged.</summary>
    AckNotification = 2
}

