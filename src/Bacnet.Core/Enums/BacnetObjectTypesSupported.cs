using System;

namespace Bacnet.Core;

/// <summary>
/// Identifies which BACnet object types are supported by a device.
/// Defined in ASHRAE 135-2020 as BACnetObjectTypesSupported.
/// </summary>
/// <remarks>
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> and
/// <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// The bit string length is the number of object types the device's protocol revision defines
/// (63 for 135-2016 to 135-2020, 65 once color and color-temperature exist).
/// Bit 64 and above cannot be held by this enum; read them with the <see cref="BacnetBitString"/> indexer.
/// </remarks>
[Flags]
public enum BacnetObjectTypesSupported : ulong
{
    /// <summary>No object types supported.</summary>
    None = 0,

    /// <summary>Bit 0: analog-input</summary>
    AnalogInput = 1UL << 0,

    /// <summary>Bit 1: analog-output</summary>
    AnalogOutput = 1UL << 1,

    /// <summary>Bit 2: analog-value</summary>
    AnalogValue = 1UL << 2,

    /// <summary>Bit 3: binary-input</summary>
    BinaryInput = 1UL << 3,

    /// <summary>Bit 4: binary-output</summary>
    BinaryOutput = 1UL << 4,

    /// <summary>Bit 5: binary-value</summary>
    BinaryValue = 1UL << 5,

    /// <summary>Bit 6: calendar</summary>
    Calendar = 1UL << 6,

    /// <summary>Bit 7: command</summary>
    Command = 1UL << 7,

    /// <summary>Bit 8: device</summary>
    Device = 1UL << 8,

    /// <summary>Bit 9: event-enrollment</summary>
    EventEnrollment = 1UL << 9,

    /// <summary>Bit 10: file</summary>
    File = 1UL << 10,

    /// <summary>Bit 11: group</summary>
    Group = 1UL << 11,

    /// <summary>Bit 12: loop</summary>
    Loop = 1UL << 12,

    /// <summary>Bit 13: multi-state-input</summary>
    MultiStateInput = 1UL << 13,

    /// <summary>Bit 14: multi-state-output</summary>
    MultiStateOutput = 1UL << 14,

    /// <summary>Bit 15: notification-class</summary>
    NotificationClass = 1UL << 15,

    /// <summary>Bit 16: program</summary>
    Program = 1UL << 16,

    /// <summary>Bit 17: schedule</summary>
    Schedule = 1UL << 17,

    /// <summary>Bit 18: averaging</summary>
    Averaging = 1UL << 18,

    /// <summary>Bit 19: multi-state-value</summary>
    MultiStateValue = 1UL << 19,

    /// <summary>Bit 20: trend-log</summary>
    TrendLog = 1UL << 20,

    /// <summary>Bit 21: life-safety-point</summary>
    LifeSafetyPoint = 1UL << 21,

    /// <summary>Bit 22: life-safety-zone</summary>
    LifeSafetyZone = 1UL << 22,

    /// <summary>Bit 23: accumulator</summary>
    Accumulator = 1UL << 23,

    /// <summary>Bit 24: pulse-converter</summary>
    PulseConverter = 1UL << 24,

    /// <summary>Bit 25: event-log</summary>
    EventLog = 1UL << 25,

    /// <summary>Bit 26: global-group</summary>
    GlobalGroup = 1UL << 26,

    /// <summary>Bit 27: trend-log-multiple</summary>
    TrendLogMultiple = 1UL << 27,

    /// <summary>Bit 28: load-control</summary>
    LoadControl = 1UL << 28,

    /// <summary>Bit 29: structured-view</summary>
    StructuredView = 1UL << 29,

    /// <summary>Bit 30: access-door</summary>
    AccessDoor = 1UL << 30,

    /// <summary>Bit 31: timer</summary>
    Timer = 1UL << 31,

    /// <summary>Bit 32: access-credential</summary>
    AccessCredential = 1UL << 32,

    /// <summary>Bit 33: access-point</summary>
    AccessPoint = 1UL << 33,

    /// <summary>Bit 34: access-rights</summary>
    AccessRights = 1UL << 34,

    /// <summary>Bit 35: access-user</summary>
    AccessUser = 1UL << 35,

    /// <summary>Bit 36: access-zone</summary>
    AccessZone = 1UL << 36,

    /// <summary>Bit 37: credential-data-input</summary>
    CredentialDataInput = 1UL << 37,

    // Bit 38 was removed from the standard.

    /// <summary>Bit 39: bitstring-value</summary>
    BitstringValue = 1UL << 39,

    /// <summary>Bit 40: characterstring-value</summary>
    CharacterstringValue = 1UL << 40,

    /// <summary>Bit 41: datepattern-value</summary>
    DatepatternValue = 1UL << 41,

    /// <summary>Bit 42: date-value</summary>
    DateValue = 1UL << 42,

    /// <summary>Bit 43: datetimepattern-value</summary>
    DatetimepatternValue = 1UL << 43,

    /// <summary>Bit 44: datetime-value</summary>
    DatetimeValue = 1UL << 44,

    /// <summary>Bit 45: integer-value</summary>
    IntegerValue = 1UL << 45,

    /// <summary>Bit 46: large-analog-value</summary>
    LargeAnalogValue = 1UL << 46,

    /// <summary>Bit 47: octetstring-value</summary>
    OctetstringValue = 1UL << 47,

    /// <summary>Bit 48: positive-integer-value</summary>
    PositiveIntegerValue = 1UL << 48,

    /// <summary>Bit 49: timepattern-value</summary>
    TimepatternValue = 1UL << 49,

    /// <summary>Bit 50: time-value</summary>
    TimeValue = 1UL << 50,

    /// <summary>Bit 51: notification-forwarder</summary>
    NotificationForwarder = 1UL << 51,

    /// <summary>Bit 52: alert-enrollment</summary>
    AlertEnrollment = 1UL << 52,

    /// <summary>Bit 53: channel</summary>
    Channel = 1UL << 53,

    /// <summary>Bit 54: lighting-output</summary>
    LightingOutput = 1UL << 54,

    /// <summary>Bit 55: binary-lighting-output</summary>
    BinaryLightingOutput = 1UL << 55,

    /// <summary>Bit 56: network-port</summary>
    NetworkPort = 1UL << 56,

    /// <summary>Bit 57: elevator-group</summary>
    ElevatorGroup = 1UL << 57,

    /// <summary>Bit 58: escalator</summary>
    Escalator = 1UL << 58,

    /// <summary>Bit 59: lift</summary>
    Lift = 1UL << 59,

    /// <summary>Bit 60: staging</summary>
    Staging = 1UL << 60,

    /// <summary>Bit 61: audit-log</summary>
    AuditLog = 1UL << 61,

    /// <summary>Bit 62: audit-reporter</summary>
    AuditReporter = 1UL << 62,
    /// <summary>Bit 63: color</summary>
    Color = 1UL << 63,
    // Bit 64 (color-temperature) does not fit in a 64-bit enum. Set it on the
    // BacnetBitString directly, e.g. bitString.WithBitSet((int)BacnetObjectType.ColorTemperature).
}
