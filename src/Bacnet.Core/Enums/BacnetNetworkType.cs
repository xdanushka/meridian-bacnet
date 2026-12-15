namespace Bacnet.Core;


/// <summary>
/// Defines the physical or logical link layer technology used by a network.
/// </summary>
public enum BacnetNetworkType : byte
{
    Ethernet = 0,
    Arcnet = 1,
    Mstp = 2,
    Ptp = 3,
    Lontalk = 4,
    Ipv4 = 5,
    Zigbee = 6,
    Virtual = 7,
    Ipv6 = 9,
    Serial = 10,
    SecureConnect = 11
}

