namespace Bacnet.Core;

/// <summary>
/// Defines the current direction and speed of an escalator or moving walk.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetEscalatorOperationDirection : ushort
{
    /// <summary>The operation direction or speed cannot be determined.</summary>
    Unknown = 0,

    /// <summary>The escalator is currently stationary.</summary>
    Stopped = 1,

    /// <summary>The escalator is moving Up at its normal rated operational speed.</summary>
    UpRatedSpeed = 2,

    /// <summary>The escalator is moving Up at a reduced (standby) speed.</summary>
    UpReducedSpeed = 3,

    /// <summary>The escalator is moving Down at its normal rated operational speed.</summary>
    DownRatedSpeed = 4,

    /// <summary>The escalator is moving Down at a reduced (standby) speed.</summary>
    DownReducedSpeed = 5
}

