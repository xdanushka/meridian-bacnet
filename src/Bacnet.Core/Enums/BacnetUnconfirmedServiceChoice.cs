namespace Bacnet.Core;

/// <summary>
/// Identifies the specific unconfirmed service being sent.
/// Defined in ASHRAE 135-2020 as BACnetUnconfirmedServiceChoice.
/// </summary>
public enum BacnetUnconfirmedServiceChoice : byte
{
    /// <summary>0 – i-am</summary>
    IAm = 0,
    /// <summary>1 – i-have</summary>
    IHave = 1,
    /// <summary>2 – unconfirmed-cov-notification</summary>
    UnconfirmedCovNotification = 2,
    /// <summary>3 – unconfirmed-event-notification</summary>
    UnconfirmedEventNotification = 3,
    /// <summary>4 – unconfirmed-private-transfer</summary>
    UnconfirmedPrivateTransfer = 4,
    /// <summary>5 – unconfirmed-text-message</summary>
    UnconfirmedTextMessage = 5,
    /// <summary>6 – time-synchronization</summary>
    TimeSynchronization = 6,
    /// <summary>7 – who-has</summary>
    WhoHas = 7,
    /// <summary>8 – who-is</summary>
    WhoIs = 8,
    /// <summary>9 – utc-time-synchronization</summary>
    UtcTimeSynchronization = 9,
    /// <summary>10 – write-group</summary>
    WriteGroup = 10,
    /// <summary>11 – unconfirmed-cov-notification-multiple</summary>
    UnconfirmedCovNotificationMultiple = 11,
    /// <summary>12 – unconfirmed-audit-notification</summary>
    UnconfirmedAuditNotification = 12,
    /// <summary>13 – who-Am-I</summary>
    WhoAmI = 13,
    /// <summary>14 – you-Are</summary>
    YouAre = 14,
}
