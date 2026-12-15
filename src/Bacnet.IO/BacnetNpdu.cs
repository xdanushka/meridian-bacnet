using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// Represents the parsed BACnet Network Protocol Data Unit (NPDU).
/// Ensures zero-heap allocation by using the value-type BacnetAddress for routing.
/// </summary>
public readonly struct BacnetNpdu
{
    public bool IsNetworkMessage { get; }
    public bool ExpectingReply { get; }
    public byte Priority { get; }

    public BacnetAddress? Destination { get; }
    public BacnetAddress? Source { get; }

    public byte? HopCount { get; }

    public byte? NetworkMessageType { get; }
    public ushort? VendorId { get; }

    public BacnetNpdu(
        bool isNetworkMessage, 
        bool expectingReply, 
        byte priority, 
        BacnetAddress? destination = null, 
        BacnetAddress? source = null, 
        byte? hopCount = null, 
        byte? networkMessageType = null, 
        ushort? vendorId = null)
    {
        IsNetworkMessage = isNetworkMessage;
        ExpectingReply = expectingReply;
        Priority = priority;
        Destination = destination;
        Source = source;
        HopCount = hopCount;
        NetworkMessageType = networkMessageType;
        VendorId = vendorId;
    }
}
