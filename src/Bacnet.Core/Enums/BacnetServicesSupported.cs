using System;

namespace Bacnet.Core;

/// <summary>
/// Identifies which BACnet services are supported by a device.
/// Defined in ASHRAE 135-2020 as BACnetServicesSupported.
/// </summary>
/// <remarks>
/// Bit indices match the BACnet standard definition exactly.
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> with <c>bitCount: 49</c>
/// and <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// </remarks>
[Flags]
public enum BacnetServicesSupported : ulong
{
    /// <summary>No services supported.</summary>
    None = 0,

    // -----------------------------------------------
    // Alarm and Event Services
    // -----------------------------------------------

    /// <summary>Bit 0: acknowledge-alarm</summary>
    AcknowledgeAlarm = 1UL << 0,

    /// <summary>Bit 1: confirmed-cov-notification</summary>
    ConfirmedCovNotification = 1UL << 1,

    /// <summary>Bit 2: confirmed-event-notification</summary>
    ConfirmedEventNotification = 1UL << 2,

    /// <summary>Bit 3: get-alarm-summary</summary>
    GetAlarmSummary = 1UL << 3,

    /// <summary>Bit 4: get-enrollment-summary</summary>
    GetEnrollmentSummary = 1UL << 4,

    /// <summary>Bit 5: subscribe-cov</summary>
    SubscribeCov = 1UL << 5,

    // -----------------------------------------------
    // File Access Services
    // -----------------------------------------------

    /// <summary>Bit 6: atomic-read-file</summary>
    AtomicReadFile = 1UL << 6,

    /// <summary>Bit 7: atomic-write-file</summary>
    AtomicWriteFile = 1UL << 7,

    // -----------------------------------------------
    // Object Access Services
    // -----------------------------------------------

    /// <summary>Bit 8: add-list-element</summary>
    AddListElement = 1UL << 8,

    /// <summary>Bit 9: remove-list-element</summary>
    RemoveListElement = 1UL << 9,

    /// <summary>Bit 10: create-object</summary>
    CreateObject = 1UL << 10,

    /// <summary>Bit 11: delete-object</summary>
    DeleteObject = 1UL << 11,

    /// <summary>Bit 12: read-property</summary>
    ReadProperty = 1UL << 12,

    /// <summary>Bit 14: read-property-multiple</summary>
    ReadPropertyMultiple = 1UL << 14,

    /// <summary>Bit 15: write-property</summary>
    WriteProperty = 1UL << 15,

    /// <summary>Bit 16: write-property-multiple</summary>
    WritePropertyMultiple = 1UL << 16,

    // -----------------------------------------------
    // Remote Device Management Services
    // -----------------------------------------------

    /// <summary>Bit 17: device-communication-control</summary>
    DeviceCommunicationControl = 1UL << 17,

    /// <summary>Bit 18: confirmed-private-transfer</summary>
    ConfirmedPrivateTransfer = 1UL << 18,

    /// <summary>Bit 19: confirmed-text-message</summary>
    ConfirmedTextMessage = 1UL << 19,

    /// <summary>Bit 20: reinitialize-device</summary>
    ReinitializeDevice = 1UL << 20,

    // -----------------------------------------------
    // Virtual Terminal Services
    // -----------------------------------------------

    /// <summary>Bit 21: vt-open</summary>
    VtOpen = 1UL << 21,

    /// <summary>Bit 22: vt-close</summary>
    VtClose = 1UL << 22,

    /// <summary>Bit 23: vt-data</summary>
    VtData = 1UL << 23,

    // -----------------------------------------------
    // Unconfirmed Services
    // -----------------------------------------------

    /// <summary>Bit 26: i-am</summary>
    IAm = 1UL << 26,

    /// <summary>Bit 27: i-have</summary>
    IHave = 1UL << 27,

    /// <summary>Bit 28: unconfirmed-cov-notification</summary>
    UnconfirmedCovNotification = 1UL << 28,

    /// <summary>Bit 29: unconfirmed-event-notification</summary>
    UnconfirmedEventNotification = 1UL << 29,

    /// <summary>Bit 30: unconfirmed-private-transfer</summary>
    UnconfirmedPrivateTransfer = 1UL << 30,

    /// <summary>Bit 31: unconfirmed-text-message</summary>
    UnconfirmedTextMessage = 1UL << 31,

    /// <summary>Bit 32: time-synchronization</summary>
    TimeSynchronization = 1UL << 32,

    /// <summary>Bit 33: who-has</summary>
    WhoHas = 1UL << 33,

    /// <summary>Bit 34: who-is</summary>
    WhoIs = 1UL << 34,

    // -----------------------------------------------
    // Services added after 1995
    // -----------------------------------------------

    /// <summary>Bit 35: read-range (Object Access Service)</summary>
    ReadRange = 1UL << 35,

    /// <summary>Bit 36: utc-time-synchronization (Remote Device Management)</summary>
    UtcTimeSynchronization = 1UL << 36,

    /// <summary>Bit 37: life-safety-operation (Alarm and Event)</summary>
    LifeSafetyOperation = 1UL << 37,

    /// <summary>Bit 38: subscribe-cov-property (Alarm and Event)</summary>
    SubscribeCovProperty = 1UL << 38,

    /// <summary>Bit 39: get-event-information (Alarm and Event)</summary>
    GetEventInformation = 1UL << 39,

    /// <summary>Bit 40: write-group (Object Access)</summary>
    WriteGroup = 1UL << 40,

    // -----------------------------------------------
    // Services added after 2012
    // -----------------------------------------------

    /// <summary>Bit 41: subscribe-cov-property-multiple (Alarm and Event)</summary>
    SubscribeCovPropertyMultiple = 1UL << 41,

    /// <summary>Bit 42: confirmed-cov-notification-multiple (Alarm and Event)</summary>
    ConfirmedCovNotificationMultiple = 1UL << 42,

    /// <summary>Bit 43: unconfirmed-cov-notification-multiple (Alarm and Event)</summary>
    UnconfirmedCovNotificationMultiple = 1UL << 43,

    // -----------------------------------------------
    // Services added after 2016
    // -----------------------------------------------

    /// <summary>Bit 44: confirmed-audit-notification (Alarm and Event)</summary>
    ConfirmedAuditNotification = 1UL << 44,

    /// <summary>Bit 45: audit-log-query (Object Access)</summary>
    AuditLogQuery = 1UL << 45,

    /// <summary>Bit 46: unconfirmed-audit-notification (Alarm and Event)</summary>
    UnconfirmedAuditNotification = 1UL << 46,

    /// <summary>Bit 47: who-Am-I (Remote Device Management)</summary>
    WhoAmI = 1UL << 47,

    /// <summary>Bit 48: you-Are (Remote Device Management)</summary>
    YouAre = 1UL << 48,
    // Bit 49 (auth-request) was added in 135-2024. It is left out so that devices advertising
    // the 135-2020 49-bit Protocol_Services_Supported string stay consistent with this enum.
}
