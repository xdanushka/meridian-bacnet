namespace Bacnet.Core;

/// <summary>
/// Identifies the specific confirmed service being requested or acknowledged.
/// Defined in ASHRAE 135-2020 as BACnetConfirmedServiceChoice.
/// </summary>
public enum BacnetConfirmedServiceChoice : byte
{
    // Alarm and Event Services
    /// <summary>0 – acknowledge-alarm</summary>
    AcknowledgeAlarm = 0,
    /// <summary>1 – confirmed-cov-notification</summary>
    ConfirmedCovNotification = 1,
    /// <summary>2 – confirmed-event-notification</summary>
    ConfirmedEventNotification = 2,
    /// <summary>3 – get-alarm-summary</summary>
    GetAlarmSummary = 3,
    /// <summary>4 – get-enrollment-summary</summary>
    GetEnrollmentSummary = 4,
    /// <summary>5 – subscribe-cov</summary>
    SubscribeCov = 5,

    // File Access Services
    /// <summary>6 – atomic-read-file</summary>
    AtomicReadFile = 6,
    /// <summary>7 – atomic-write-file</summary>
    AtomicWriteFile = 7,

    // Object Access Services
    /// <summary>8 – add-list-element</summary>
    AddListElement = 8,
    /// <summary>9 – remove-list-element</summary>
    RemoveListElement = 9,
    /// <summary>10 – create-object</summary>
    CreateObject = 10,
    /// <summary>11 – delete-object</summary>
    DeleteObject = 11,
    /// <summary>12 – read-property</summary>
    ReadProperty = 12,
    // 13 was read-property-conditional, removed in revision 12
    /// <summary>14 – read-property-multiple</summary>
    ReadPropertyMultiple = 14,
    /// <summary>15 – write-property</summary>
    WriteProperty = 15,
    /// <summary>16 – write-property-multiple</summary>
    WritePropertyMultiple = 16,

    // Remote Device Management Services
    /// <summary>17 – device-communication-control</summary>
    DeviceCommunicationControl = 17,
    /// <summary>18 – confirmed-private-transfer</summary>
    ConfirmedPrivateTransfer = 18,
    /// <summary>19 – confirmed-text-message</summary>
    ConfirmedTextMessage = 19,
    /// <summary>20 – reinitialize-device</summary>
    ReinitializeDevice = 20,

    // Virtual Terminal Services
    /// <summary>21 – vt-open</summary>
    VtOpen = 21,
    /// <summary>22 – vt-close</summary>
    VtClose = 22,
    /// <summary>23 – vt-data</summary>
    VtData = 23,

    // Services added after 1995
    /// <summary>26 – read-range</summary>
    ReadRange = 26,
    /// <summary>27 – life-safety-operation</summary>
    LifeSafetyOperation = 27,
    /// <summary>28 – subscribe-cov-property</summary>
    SubscribeCovProperty = 28,
    /// <summary>29 – get-event-information</summary>
    GetEventInformation = 29,

    // Services added after 2012
    /// <summary>30 – subscribe-cov-property-multiple</summary>
    SubscribeCovPropertyMultiple = 30,
    /// <summary>31 – confirmed-cov-notification-multiple</summary>
    ConfirmedCovNotificationMultiple = 31,

    // Services added after 2016
    /// <summary>32 – confirmed-audit-notification</summary>
    ConfirmedAuditNotification = 32,
    /// <summary>33 – audit-log-query</summary>
    AuditLogQuery = 33,
    /// <summary>34 - auth-request (135-2024)</summary>
    AuthRequest = 34,
}
