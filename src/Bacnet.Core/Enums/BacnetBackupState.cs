namespace Bacnet.Core;


/// <summary>
/// Defines the current state of a device's backup or restore process.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetBackupState : ushort
{
    /// <summary>The device is not currently performing a backup or restore operation.</summary>
    Idle = 0,

    /// <summary>The device is preparing internal resources to perform a backup.</summary>
    PreparingForBackup = 1,

    /// <summary>The device is preparing internal resources to perform a restore.</summary>
    PreparingForRestore = 2,

    /// <summary>A backup operation is currently in progress.</summary>
    PerformingABackup = 3,

    /// <summary>A restore operation is currently in progress.</summary>
    PerformingARestore = 4,

    /// <summary>The last attempt to perform a backup failed.</summary>
    BackupFailure = 5,

    /// <summary>The last attempt to perform a restore failed.</summary>
    RestoreFailure = 6
}

