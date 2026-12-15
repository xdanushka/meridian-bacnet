namespace Bacnet.Core;


/// <summary>
/// Defines the method used to access the data within a BACnet File object.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetFileAccessMethod : ushort
{
    /// <summary>
    /// The file is accessed as a collection of variable-length records.
    /// Operations use record numbers as offsets.
    /// </summary>
    RecordAccess = 0,

    /// <summary>
    /// The file is accessed as a continuous stream of octets (bytes).
    /// Operations use byte positions as offsets.
    /// </summary>
    StreamAccess = 1
}
