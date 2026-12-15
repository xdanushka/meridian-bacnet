namespace Bacnet.Core;

/// <summary>
/// Defines the command values that can be sent to a door object.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetDoorValue : ushort
{
    /// <summary>Command the door to lock.</summary>
    Lock = 0,

    /// <summary>Command the door to unlock.</summary>
    Unlock = 1,

    /// <summary>Momentarily unlock the door (standard pulse).</summary>
    PulseUnlock = 2,

    /// <summary>Unlock the door for an extended pulse duration.</summary>
    ExtendedPulseUnlock = 3
}

