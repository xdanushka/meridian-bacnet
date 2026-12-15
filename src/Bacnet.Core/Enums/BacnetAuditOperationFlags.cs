using System;

namespace Bacnet.Core;

/// <summary>
/// Bitstring representing various BACnet operations for audit logging.
/// Defined in ASHRAE 135-2020 as BACnetAuditOperationFlags.
/// </summary>
[Flags]
public enum BacnetAuditOperationFlags : uint
{
    Read = 1u << 0,
    Write = 1u << 1,
    Create = 1u << 2,
    Delete = 1u << 3,
    LifeSafety = 1u << 4,
    AcknowledgeAlarm = 1u << 5,
    DeviceDisableComm = 1u << 6,
    DeviceEnableComm = 1u << 7,
    DeviceReset = 1u << 8,
    DeviceBackup = 1u << 9,
    DeviceRestore = 1u << 10,
    Subscription = 1u << 11,
    Notification = 1u << 12,
    AuditingFailure = 1u << 13,
    NetworkChanges = 1u << 14,
    General = 1u << 15
}
