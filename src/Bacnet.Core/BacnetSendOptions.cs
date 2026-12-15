namespace Bacnet.Core;

/// <summary>Network-layer options for one outgoing APDU.</summary>
public readonly record struct BacnetSendOptions
{
    /// <summary>
    /// The NPDU data-expecting-reply bit. Null derives it from the APDU (Clause 6.2.2: confirmed
    /// requests and segmented ComplexACKs expect a reply).
    /// </summary>
    public bool? ExpectingReply { get; init; }

    /// <summary>NPDU network priority: 0 normal, 1 urgent, 2 critical equipment, 3 life safety.</summary>
    public byte Priority { get; init; }

    /// <summary>
    /// The port (data link name) to send on. Null lets the network layer choose: the port the
    /// peer was last heard on, the port of the route, or every port for broadcasts.
    /// </summary>
    public string? Port { get; init; }

    /// <summary>
    /// The next hop for a destination on a remote network (a router's MAC on <see cref="Port"/>,
    /// network 0). Null uses the route table.
    /// </summary>
    public BacnetAddress? NextHop { get; init; }
}