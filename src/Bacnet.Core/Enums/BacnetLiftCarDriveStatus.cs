namespace Bacnet.Core;



/// <summary>
/// Defines the current operational state of the lift car's drive system.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-1023 are reserved for definition by ASHRAE.
/// Enumerated values 1024-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLiftCarDriveStatus : ushort
{
    /// <summary>The drive status cannot be determined.</summary>
    Unknown = 0,

    /// <summary>The drive is not currently moving the car.</summary>
    Stationary = 1,

    /// <summary>The drive is currently applying brakes to stop or hold the car.</summary>
    Braking = 2,

    /// <summary>The drive is currently increasing speed.</summary>
    Accelerate = 3,

    /// <summary>The drive is currently reducing speed.</summary>
    Decelerate = 4,

    /// <summary>The drive is moving the car at its normal rated operational speed.</summary>
    RatedSpeed = 5,

    /// <summary>The drive is performing a move spanning exactly one floor.</summary>
    SingleFloorJump = 6,

    /// <summary>The drive is performing a move spanning exactly two floors.</summary>
    TwoFloorJump = 7,

    /// <summary>The drive is performing a move spanning exactly three floors.</summary>
    ThreeFloorJump = 8,

    /// <summary>The drive is performing a move spanning more than three floors.</summary>
    MultiFloorJump = 9
}
