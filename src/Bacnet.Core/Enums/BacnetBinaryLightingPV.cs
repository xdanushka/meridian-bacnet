namespace Bacnet.Core;


/// <summary>
/// Defines the present value for binary lighting output objects.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-255 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetBinaryLightingPV : byte
{
    /// <summary>Lights are commanded to the Off state.</summary>
    Off = 0,

    /// <summary>Lights are commanded to the On state.</summary>
    On = 1,

    /// <summary>
    /// Initiates a "warn" sequence (e.g., flickering) to notify occupants 
    /// that a change is imminent.
    /// </summary>
    Warn = 2,

    /// <summary>
    /// Initiates a "warn" sequence, after which the lights will transition to Off.
    /// </summary>
    WarnOff = 3,

    /// <summary>
    /// Initiates a "warn" sequence, after which the current priority level 
    /// will be relinquished.
    /// </summary>
    WarnRelinquish = 4,

    /// <summary>Stops any currently active warn sequence.</summary>
    Stop = 5,
    /// <summary>Toggles the lights between On and Off.</summary>
    Toggle = 6
}

