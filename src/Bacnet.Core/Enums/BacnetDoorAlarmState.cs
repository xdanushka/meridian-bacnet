namespace Bacnet.Core;


/// <summary>
/// Defines the alarm or specialized operational state of a door.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-255 are reserved for definition by ASHRAE.
/// Enumerated values 256-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetDoorAlarmState : ushort
{
    /// <summary>The door is in a normal state; no alarms active.</summary>
    Normal = 0,

    /// <summary>The door is in a general alarm state.</summary>
    Alarm = 1,

    /// <summary>The door has been held open past the permitted duration.</summary>
    DoorOpenTooLong = 2,

    /// <summary>The door was opened without a valid credential or request-to-exit.</summary>
    ForcedOpen = 3,

    /// <summary>The door hardware or enclosure has been tampered with.</summary>
    Tamper = 4,

    /// <summary>A fault has been detected in the door monitoring or control circuit.</summary>
    DoorFault = 5,

    /// <summary>The door is in a high-security lockdown state.</summary>
    LockDown = 6,

    /// <summary>The door is in a free-access (unlocked) state.</summary>
    FreeAccess = 7,

    /// <summary>The door is open for egress (exit).</summary>
    EgressOpen = 8
}

