namespace Bacnet.Core;


/// <summary>
/// Defines the operational mode of an escalator or moving walk.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetEscalatorMode : ushort
{
    /// <summary>The current mode of the escalator cannot be determined.</summary>
    Unknown = 0,

    /// <summary>The escalator is currently stopped.</summary>
    Stop = 1,

    /// <summary>The escalator is running in the upward direction.</summary>
    Up = 2,

    /// <summary>The escalator is running in the downward direction.</summary>
    Down = 3,

    /// <summary>The escalator is in inspection mode (manual control for maintenance).</summary>
    Inspection = 4,

    /// <summary>The escalator is out of service and not available for public use.</summary>
    OutOfService = 5
}

