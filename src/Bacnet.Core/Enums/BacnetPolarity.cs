namespace Bacnet.Core;


/// <summary>
/// Defines the relationship between the physical state of an input or output 
/// and the logical state (Active/Inactive) of the object.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetPolarity : ushort
{
    /// <summary>
    /// Physical "ON" or "HIGH" corresponds to the logical state ACTIVE (1).
    /// Physical "OFF" or "LOW" corresponds to the logical state INACTIVE (0).
    /// </summary>
    Normal = 0,

    /// <summary>
    /// Physical "ON" or "HIGH" corresponds to the logical state INACTIVE (0).
    /// Physical "OFF" or "LOW" corresponds to the logical state ACTIVE (1).
    /// </summary>
    Reverse = 1
}
