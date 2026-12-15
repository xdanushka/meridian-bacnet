namespace Bacnet.Core;


/// <summary>
/// Defines the current event or alarm state of an object.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetEventState : ushort
{
    /// <summary>The object is in a normal state; no alarm or fault conditions exist.</summary>
    Normal = 0,

    /// <summary>A fault has been detected (e.g., a hardware failure or communication loss).</summary>
    Fault = 1,

    /// <summary>The object is in an off-normal state (used for multi-state or binary objects).</summary>
    Offnormal = 2,

    /// <summary>The value has exceeded a defined high limit.</summary>
    HighLimit = 3,

    /// <summary>The value has dropped below a defined low limit.</summary>
    LowLimit = 4,

    /// <summary>A life-safety related alarm condition exists.</summary>
    LifeSafetyAlarm = 5
}

