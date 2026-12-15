namespace Bacnet.Core;

/// <summary>The reason for the most recent device restart.</summary>
public enum BacnetRestartReason : byte
{
    Unknown = 0,
    Coldstart = 1,
    Warmstart = 2,
    DetectedPowerLost = 3,
    DetectedPoweredOff = 4,
    HardwareWatchdog = 5,
    SoftwareWatchdog = 6,
    Suspended = 7,
    ActivateChanges = 8
}

