namespace Bacnet.Core;


/// <summary>
/// Defines specific fault conditions for escalator and moving walk systems.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetEscalatorFault : ushort
{
    /// <summary>A general fault in the escalator controller.</summary>
    ControllerFault = 0,

    /// <summary>A fault in the motor or the variable frequency drive (VFD).</summary>
    DriveAndMotorFault = 1,

    /// <summary>A fault in a mechanical component (e.g., chains, steps, or handrails).</summary>
    MechanicalComponentFault = 2,

    /// <summary>The escalator has exceeded its rated operational speed.</summary>
    OverspeedFault = 3,

    /// <summary>A failure in the main power supply system.</summary>
    PowerSupplyFault = 4,

    /// <summary>A fault detected by a safety device (e.g., emergency stop or safety switch).</summary>
    SafetyDeviceFault = 5,

    /// <summary>A failure in the low-voltage power supply for the controller electronics.</summary>
    ControllerSupplyFault = 6,

    /// <summary>The drive unit temperature has exceeded safe operating limits.</summary>
    DriveTemperatureExceeded = 7,

    /// <summary>A fault detected at the comb plate (e.g., an obstruction or displacement).</summary>
    CombPlateFault = 8
}

