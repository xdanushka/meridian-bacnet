using System;
using System.Collections.Generic;
using System.Net;

namespace Bacnet.Net.IP;

/// <summary>Whether other programs may bind the same UDP address and port.</summary>
public enum BacnetIpPortSharing
{
    /// <summary>
    /// Only this link may use the port (default). Another program on the same port could
    /// otherwise receive the unicast answers meant for this one, without either noticing.
    /// </summary>
    Exclusive,

    /// <summary>
    /// Other programs may bind the same port (address reuse), for tools that must run beside
    /// others on 47808. Unicast answers then go to whichever socket the operating system picks.
    /// </summary>
    Shared
}

/// <summary>Settings of a <see cref="BacnetIpDataLink"/>.</summary>
public sealed record BacnetIpDataLinkOptions
{
    /// <summary>The local IPv4 address to bind (a specific interface address, or <see cref="IPAddress.Any"/>).</summary>
    public required IPAddress LocalAddress { get; init; }

    /// <summary>The UDP port. Default 47808 (0xBAC0).</summary>
    public int Port { get; init; } = 47808;

    /// <summary>Port sharing. Default <see cref="BacnetIpPortSharing.Exclusive"/>.</summary>
    public BacnetIpPortSharing PortSharing { get; init; } = BacnetIpPortSharing.Exclusive;

    /// <summary>
    /// BBMDs to register with as a foreign device (Annex J.5), for a link on a subnet without a
    /// BBMD of its own. While any is configured, broadcasts go to the BBMDs as
    /// Distribute-Broadcast-To-Network instead of the local subnet.
    /// </summary>
    public IReadOnlyList<IPEndPoint> ForeignDeviceBbmds { get; init; } = Array.Empty<IPEndPoint>();

    /// <summary>Time-to-live asked for in Register-Foreign-Device; re-registration happens at half of it. Default 300 s.</summary>
    public TimeSpan ForeignDeviceTimeToLive { get; init; } = TimeSpan.FromSeconds(300);

    /// <summary>The data link (port) name. Default "BACnet/IP".</summary>
    public string Name { get; init; } = "BACnet/IP";
}

/// <summary>A BVLC-Result received from a BBMD (Annex J.2.1).</summary>
/// <param name="Source">The BBMD.</param>
/// <param name="ResultCode">0 for success, else the NAK code (0x0010 write-BDT, 0x0020 read-BDT, 0x0030 register-foreign-device, 0x0040 read-FDT, 0x0050 delete-FDT-entry, 0x0060 distribute-broadcast).</param>
public sealed record BvlcResult(IPEndPoint Source, ushort ResultCode)
{
    /// <summary>True for a successful completion.</summary>
    public bool IsSuccess => ResultCode == 0;
}

/// <summary>Foreign device registration with one BBMD.</summary>
/// <param name="Bbmd">The BBMD.</param>
/// <param name="Registered">True after the BBMD acknowledged the last registration.</param>
/// <param name="LastResult">The BBMD's last answer, or null before the first one.</param>
/// <param name="RegisteredAt">When the last successful registration was acknowledged.</param>
public sealed record ForeignDeviceRegistrationState(IPEndPoint Bbmd, bool Registered, BvlcResult? LastResult, DateTimeOffset? RegisteredAt);