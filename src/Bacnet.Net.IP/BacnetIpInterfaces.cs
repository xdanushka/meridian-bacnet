using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Bacnet.Net.IP;

/// <summary>A local IPv4 address a BACnet/IP link can bind to.</summary>
/// <param name="Address">The unicast address.</param>
/// <param name="Mask">The subnet mask, when known.</param>
/// <param name="Broadcast">The subnet's directed broadcast address.</param>
/// <param name="InterfaceName">The interface name.</param>
/// <param name="InterfaceType">The interface type.</param>
/// <param name="IsUp">True when the interface is up.</param>
/// <param name="Description">The interface description.</param>
public sealed record BacnetIpInterface(IPAddress Address, IPAddress? Mask, IPAddress Broadcast, string InterfaceName, string InterfaceType, bool IsUp, string Description);

/// <summary>Lists the local IPv4 addresses (P9).</summary>
public static class BacnetIpInterfaces
{
    /// <summary>Every IPv4 unicast address of every interface, loopback included.</summary>
    public static IReadOnlyList<BacnetIpInterface> GetIPv4Interfaces()
    {
        var result = new List<BacnetIpInterface>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                foreach (var unicast in ni.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }
                    var mask = SafeMask(unicast);
                    result.Add(new BacnetIpInterface(unicast.Address, mask, Broadcast(unicast.Address, mask), ni.Name,
                        ni.NetworkInterfaceType.ToString(), ni.OperationalStatus == OperationalStatus.Up, ni.Description));
                }
            }
        }
        catch (NetworkInformationException)
        {
            // Interface enumeration can fail on restricted hosts.
        }
        return result;
    }

    /// <summary>The directed broadcast address of the subnet <paramref name="address"/> is on; 255.255.255.255 when unknown.</summary>
    public static IPAddress GetBroadcastAddress(IPAddress address)
    {
        if (address.Equals(IPAddress.Any) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return IPAddress.Broadcast;
        }
        foreach (var candidate in GetIPv4Interfaces())
        {
            if (candidate.Address.Equals(address) && candidate.IsUp)
            {
                return candidate.Broadcast;
            }
        }
        return IPAddress.Broadcast;
    }

    /// <summary>True when <paramref name="address"/> is assigned to a local interface (or is Any).</summary>
    public static bool IsLocalAddress(IPAddress address)
    {
        if (address.Equals(IPAddress.Any))
        {
            return true;
        }
        foreach (var candidate in GetIPv4Interfaces())
        {
            if (candidate.Address.Equals(address))
            {
                return true;
            }
        }
        return false;
    }

    private static IPAddress? SafeMask(UnicastIPAddressInformation unicast)
    {
        try
        {
            return unicast.IPv4Mask;
        }
        catch (PlatformNotSupportedException)
        {
            return null;
        }
    }

    private static IPAddress Broadcast(IPAddress address, IPAddress? mask)
    {
        if (mask == null)
        {
            return IPAddress.Broadcast;
        }
        var ip = address.GetAddressBytes();
        var m = mask.GetAddressBytes();
        if (ip.Length != m.Length)
        {
            return IPAddress.Broadcast;
        }
        var b = new byte[ip.Length];
        for (var i = 0; i < ip.Length; i++)
        {
            b[i] = (byte)(ip[i] | ~m[i]);
        }
        return new IPAddress(b);
    }
}