namespace Bacnet.Core;


/// <summary>
/// Defines the operational mode of a BACnet/IP device.
/// Based on ASHRAE Standard 135-2020, Annex J.
/// </summary>
public enum BacnetIPMode : ushort
{
    /// <summary>
    /// Standard BACnet/IP node. Communicates directly with other nodes 
    /// on the same local IP subnet.
    /// </summary>
    Normal = 0,

    /// <summary>
    /// Foreign Device. A node that resides on a different IP subnet and 
    /// registers with a BBMD to send and receive broadcast messages.
    /// </summary>
    Foreign = 1,

    /// <summary>
    /// BACnet Broadcast Management Device (BBMD). Manages the distribution 
    /// of BACnet broadcast messages across IP subnet boundaries.
    /// </summary>
    Bbmd = 2
}
