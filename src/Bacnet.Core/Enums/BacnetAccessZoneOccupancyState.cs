namespace Bacnet.Core;


/// <summary>
/// Defines the occupancy state of an access zone based on predefined limits.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessZoneOccupancyState : ushort
{
    /// <summary>Occupancy is within the normal operating range.</summary>
    Normal = 0,

    /// <summary>Occupancy is below the defined lower occupancy limit.</summary>
    BelowLowerLimit = 1,

    /// <summary>Occupancy is exactly at the lower occupancy limit.</summary>
    AtLowerLimit = 2,

    /// <summary>Occupancy is exactly at the upper occupancy limit.</summary>
    AtUpperLimit = 3,

    /// <summary>Occupancy has exceeded the upper occupancy limit.</summary>
    AboveUpperLimit = 4,

    /// <summary>Occupancy tracking is currently disabled for this zone.</summary>
    Disabled = 5,

    /// <summary>Occupancy tracking is not supported by this device or zone.</summary>
    NotSupported = 6
}

