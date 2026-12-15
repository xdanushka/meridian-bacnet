namespace Bacnet.Core;


/// <summary>
/// Defines the operating mode or algorithm currently in effect for a life safety object.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-255 are reserved for definition by ASHRAE.
/// Enumerated values 256-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLifeSafetyMode : ushort
{
    /// <summary>The life safety function is off.</summary>
    Off = 0,

    /// <summary>The life safety function is on.</summary>
    On = 1,

    /// <summary>The system is in a test mode; alarms may be locally indicated but not reported.</summary>
    Test = 2,

    /// <summary>The area is manned; specific alarm algorithms for occupied spaces are active.</summary>
    Manned = 3,

    /// <summary>The area is unmanned; specific alarm algorithms for vacant spaces are active.</summary>
    Unmanned = 4,

    /// <summary>The system is armed and monitoring for intrusions or events.</summary>
    Armed = 5,

    /// <summary>The system is disarmed.</summary>
    Disarmed = 6,

    /// <summary>A transitional state before the system becomes fully armed.</summary>
    Prearmed = 7,

    /// <summary>A mode characterized by slow response or scanning (e.g., power saving).</summary>
    Slow = 8,

    /// <summary>A mode characterized by fast response or high-frequency scanning.</summary>
    Fast = 9,

    /// <summary>The sensing or control device is physically or logically disconnected.</summary>
    Disconnected = 10,

    /// <summary>The life safety algorithm is enabled.</summary>
    Enabled = 11,

    /// <summary>The life safety algorithm is disabled.</summary>
    Disabled = 12,

    /// <summary>Automatic release of fire suppression or security locks is disabled.</summary>
    AutomaticReleaseDisabled = 13,

    /// <summary>The system is operating in its default power-up mode.</summary>
    Default = 14,

    /// <summary>OEO: Occupant Evacuation Operation alarm is activated.</summary>
    ActivatedOeoAlarm = 15,

    /// <summary>OEO: Occupant Evacuation Operation evacuation mode is active.</summary>
    ActivatedOeoEvacuate = 16,

    /// <summary>OEO: Phase 1 recall of elevators is active for evacuation.</summary>
    ActivatedOeoPhase1Recall = 17,

    /// <summary>OEO: Occupant Evacuation Operation is currently unavailable.</summary>
    ActivatedOeoUnavailable = 18,

    /// <summary>The life safety function has been explicitly deactivated.</summary>
    Deactivated = 19
}


