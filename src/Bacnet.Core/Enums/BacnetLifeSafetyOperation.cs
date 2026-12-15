namespace Bacnet.Core;


/// <summary>
/// Defines the specific operation or command to be performed on a life safety object.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLifeSafetyOperation : ushort
{
    /// <summary>No operation is requested.</summary>
    None = 0,

    /// <summary>Silence both audible and visual alarm indicators.</summary>
    Silence = 1,

    /// <summary>Silence only the audible alarm indicators (e.g., horns or sirens).</summary>
    SilenceAudible = 2,

    /// <summary>Silence only the visual alarm indicators (e.g., strobes or flashing lights).</summary>
    SilenceVisual = 3,

    /// <summary>Reset the life safety object to its normal state.</summary>
    Reset = 4,

    /// <summary>Reset only the active alarm condition.</summary>
    ResetAlarm = 5,

    /// <summary>Reset only the active fault condition.</summary>
    ResetFault = 6,

    /// <summary>Restore both audible and visual alarm indicators to their active state.</summary>
    Unsilence = 7,

    /// <summary>Restore audible alarm indicators to their active state.</summary>
    UnsilenceAudible = 8,

    /// <summary>Restore visual alarm indicators to their active state.</summary>
    UnsilenceVisual = 9
}
