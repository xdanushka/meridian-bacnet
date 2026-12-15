namespace Bacnet.Core;


/// <summary>
/// Defines the specific operation or action that triggered an audit event.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-31 are reserved for definition by ASHRAE.
/// Enumerated values 32-63 may be used by others subject to Clause 23 constraints.
/// Note: These values match the bit positions in BACnetAuditOperationFlags.
/// </summary>
public enum BacnetAuditOperation : byte
{
    /// <summary>A property read operation.</summary>
    Read = 0,

    /// <summary>A property write operation.</summary>
    Write = 1,

    /// <summary>An object creation operation.</summary>
    Create = 2,

    /// <summary>An object deletion operation.</summary>
    Delete = 3,

    /// <summary>A life-safety related operation or event.</summary>
    LifeSafety = 4,

    /// <summary>An alarm or event acknowledgment.</summary>
    AcknowledgeAlarm = 5,

    /// <summary>Communication has been disabled for the device.</summary>
    DeviceDisableComm = 6,

    /// <summary>Communication has been enabled for the device.</summary>
    DeviceEnableComm = 7,

    /// <summary>A device reset (warm or cold start).</summary>
    DeviceReset = 8,

    /// <summary>A device backup operation.</summary>
    DeviceBackup = 9,

    /// <summary>A device restore operation.</summary>
    DeviceRestore = 10,

    /// <summary>A subscription to a service (e.g., COV).</summary>
    Subscription = 11,

    /// <summary>A notification or event report.</summary>
    Notification = 12,

    /// <summary>An error or failure within the auditing process itself.</summary>
    AuditingFailure = 13,

    /// <summary>Changes to the network topology or configuration.</summary>
    NetworkChanges = 14,

    /// <summary>A general operation not covered by other categories.</summary>
    General = 15
}

