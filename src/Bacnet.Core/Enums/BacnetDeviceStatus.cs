namespace Bacnet.Core;


/// <summary>
/// Defines the operational status of a BACnet device.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetDeviceStatus : ushort
{
    /// <summary>The device is fully operational.</summary>
    Operational = 0,

    /// <summary>The device is operational but its configuration is read-only.</summary>
    OperationalReadOnly = 1,

    /// <summary>The device requires a configuration or software download to function.</summary>
    DownloadRequired = 2,

    /// <summary>A configuration or software download is currently in progress.</summary>
    DownloadInProgress = 3,

    /// <summary>The device is not operational.</summary>
    NonOperational = 4,

    /// <summary>The device is currently performing a backup operation.</summary>
    BackupInProgress = 5
}

