namespace Bacnet.Core;


/// <summary>
/// Defines the physical position or operational status of a door.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetDoorStatus : ushort
{
    /// <summary>The door is fully closed.</summary>
    Closed = 0,

    /// <summary>The door is fully opened.</summary>
    Opened = 1,

    /// <summary>The door position is unknown.</summary>
    Unknown = 2,

    /// <summary>A fault is preventing the door from operating correctly.</summary>
    DoorFault = 3,

    /// <summary>The door status monitoring is unused.</summary>
    Unused = 4,

    /// <summary>No status is available.</summary>
    None = 5,

    /// <summary>The door is currently in the process of closing.</summary>
    Closing = 6,

    /// <summary>The door is currently in the process of opening.</summary>
    Opening = 7,

    /// <summary>The door is locked for safety reasons (e.g., preventing access to a hazard).</summary>
    SafetyLocked = 8,

    /// <summary>The door is opened but only to a limited or partial extent.</summary>
    LimitedOpened = 9
}

