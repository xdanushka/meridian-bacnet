namespace Bacnet.Core;



/// <summary>
/// Defines the current direction of travel or movement capability for a lift (elevator) car.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLiftCarDirection : ushort
{
    /// <summary>The current direction of the lift car cannot be determined.</summary>
    Unknown = 0,

    /// <summary>No direction is currently specified or applicable.</summary>
    None = 1,

    /// <summary>The lift car is currently stationary.</summary>
    Stopped = 2,

    /// <summary>The lift car is moving in the upward direction.</summary>
    Up = 3,

    /// <summary>The lift car is moving in the downward direction.</summary>
    Down = 4,

    /// <summary>
    /// The lift car is currently handling both upward and downward requests 
    /// (often used for status indicators).
    /// </summary>
    UpAndDown = 5
}
