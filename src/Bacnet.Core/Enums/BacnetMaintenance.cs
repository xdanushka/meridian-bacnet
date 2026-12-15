namespace Bacnet.Core;


/// <summary>
/// Defines the maintenance status of a device or piece of equipment.
/// </summary>
public enum BacnetMaintenance : ushort
{
    /// <summary>No maintenance is currently required or being performed.</summary>
    None = 0,

    /// <summary>The device is currently undergoing a scheduled periodic test.</summary>
    PeriodicTest = 1,

    /// <summary>Maintenance is required, but the device remains operational.</summary>
    NeedServiceOperational = 2,

    /// <summary>Maintenance is required, and the device is currently non-functional.</summary>
    NeedServiceInoperative = 3
}

