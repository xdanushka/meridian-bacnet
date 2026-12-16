using System.Collections.Generic;
using System;
using Bacnet.Core;
using Bacnet.Core.Apdu;

namespace Bacnet.Client.Network;

/// <summary>Where a route in the route table came from.</summary>
public enum BacnetRouteSource
{
    /// <summary>Added by the application (<see cref="BacnetNetworkLayer.AddRoute"/>). Never replaced or removed by the network.</summary>
    Configured,

    /// <summary>From an I-Am-Router-To-Network message.</summary>
    Announced,

    /// <summary>From a message received through a router (SNET present).</summary>
    Learned
}

/// <summary>A route to a remote network: the router to send to, and the port it is on.</summary>
/// <param name="Network">The remote network number.</param>
/// <param name="Port">The port (data link name) the router is on.</param>
/// <param name="Router">The router's MAC on that port (network 0).</param>
/// <param name="Source">Where the route came from.</param>
/// <param name="Updated">When the route was added or last confirmed.</param>
public sealed record BacnetRoute(ushort Network, string Port, BacnetAddress Router, BacnetRouteSource Source, DateTimeOffset Updated);

/// <summary>Network layer message types (Clause 6.2.4).</summary>
public enum BacnetNetworkMessageType : byte
{
    /// <summary>Who-Is-Router-To-Network.</summary>
    WhoIsRouterToNetwork = 0x00,
    /// <summary>I-Am-Router-To-Network.</summary>
    IAmRouterToNetwork = 0x01,
    /// <summary>I-Could-Be-Router-To-Network.</summary>
    ICouldBeRouterToNetwork = 0x02,
    /// <summary>Reject-Message-To-Network.</summary>
    RejectMessageToNetwork = 0x03,
    /// <summary>Router-Busy-To-Network.</summary>
    RouterBusyToNetwork = 0x04,
    /// <summary>Router-Available-To-Network.</summary>
    RouterAvailableToNetwork = 0x05
}

/// <summary>Reject-Message-To-Network reasons (Clause 6.4.4).</summary>
public enum BacnetRejectMessageReason : byte
{
    /// <summary>Other error.</summary>
    Other = 0,
    /// <summary>The router is not directly connected to the network and cannot find a router to it.</summary>
    NotDirectlyConnected = 1,
    /// <summary>The router is busy.</summary>
    RouterBusy = 2,
    /// <summary>Unknown network layer message type.</summary>
    UnknownMessageType = 3,
    /// <summary>The message is too long to be routed.</summary>
    MessageTooLong = 4,
    /// <summary>Security error.</summary>
    SecurityError = 5,
    /// <summary>Addressing error.</summary>
    AddressingError = 6
}

/// <summary>An APDU addressed to this node.</summary>
public sealed class BacnetApduReceivedEventArgs : EventArgs
{
    /// <summary>Creates the event arguments.</summary>
    public BacnetApduReceivedEventArgs(
        BacnetAddress source,
        BacnetAddress? destination,
        string port,
        BacnetAddress linkSource,
        BacnetPduType pduType,
        ReadOnlyMemory<byte> apdu,
        bool expectingReply,
        byte priority)
    {
        Source = source;
        Destination = destination;
        Port = port;
        LinkSource = linkSource;
        PduType = pduType;
        Apdu = apdu;
        ExpectingReply = expectingReply;
        Priority = priority;
    }

    /// <summary>
    /// The sender's final address: SNET/SADR when the message came through a router, else
    /// network 0 and the data-link MAC. Reply to this address.
    /// </summary>
    public BacnetAddress Source { get; }

    /// <summary>DNET/DADR from the NPDU, or null for a message to the local network.</summary>
    public BacnetAddress? Destination { get; }

    /// <summary>The port (data link name) the message arrived on.</summary>
    public string Port { get; }

    /// <summary>The data-link MAC the frame came from (the router, for a routed message).</summary>
    public BacnetAddress LinkSource { get; }

    /// <summary>The APDU type.</summary>
    public BacnetPduType PduType { get; }

    /// <summary>The APDU (a copy owned by the event).</summary>
    public ReadOnlyMemory<byte> Apdu { get; }

    /// <summary>The NPDU data-expecting-reply bit.</summary>
    public bool ExpectingReply { get; }

    /// <summary>The NPDU network priority.</summary>
    public byte Priority { get; }

    /// <summary>True for a global broadcast (DNET 65535).</summary>
    public bool IsGlobalBroadcast => Destination is { NetworkNumber: 0xFFFF };
}

/// <summary>A network layer message received on a port, after the network layer has processed it.</summary>
public sealed class BacnetNetworkMessageReceivedEventArgs : EventArgs
{
    /// <summary>Creates the event arguments.</summary>
    public BacnetNetworkMessageReceivedEventArgs(string port, BacnetAddress linkSource, BacnetAddress? source, byte messageType, ushort? vendorId, ReadOnlyMemory<byte> data)
    {
        Port = port;
        LinkSource = linkSource;
        Source = source;
        MessageType = messageType;
        VendorId = vendorId;
        Data = data;
    }

    /// <summary>The port the message arrived on.</summary>
    public string Port { get; }
    /// <summary>The data-link MAC it came from.</summary>
    public BacnetAddress LinkSource { get; }
    /// <summary>SNET/SADR, when present.</summary>
    public BacnetAddress? Source { get; }
    /// <summary>The message type (<see cref="BacnetNetworkMessageType"/> or a proprietary value of 0x80 and up).</summary>
    public byte MessageType { get; }
    /// <summary>The vendor ID of a proprietary message.</summary>
    public ushort? VendorId { get; }
    /// <summary>The message body after the type (and vendor ID).</summary>
    public ReadOnlyMemory<byte> Data { get; }
}

/// <summary>A router reported that a network cannot be reached (Reject-Message-To-Network).</summary>
public sealed class BacnetNetworkRejectedEventArgs : EventArgs
{
    /// <summary>Creates the event arguments.</summary>
    public BacnetNetworkRejectedEventArgs(ushort network, BacnetRejectMessageReason reason, string port, BacnetAddress router)
    {
        Network = network;
        Reason = reason;
        Port = port;
        Router = router;
    }

    /// <summary>The network that cannot be reached.</summary>
    public ushort Network { get; }
    /// <summary>The router's reason.</summary>
    public BacnetRejectMessageReason Reason { get; }
    /// <summary>The port the reject arrived on.</summary>
    public string Port { get; }
    /// <summary>The router that sent it.</summary>
    public BacnetAddress Router { get; }
}

/// <summary>A router said it is busy (Router-Busy-To-Network) or available again (Router-Available-To-Network).</summary>
public sealed class BacnetRouterBusyEventArgs : EventArgs
{
    /// <summary>Creates the event arguments.</summary>
    public BacnetRouterBusyEventArgs(IReadOnlyList<ushort> networks, bool busy, string port, BacnetAddress router)
    {
        Networks = networks;
        Busy = busy;
        Port = port;
        Router = router;
    }

    /// <summary>The networks concerned; empty means every network the router serves.</summary>
    public IReadOnlyList<ushort> Networks { get; }
    /// <summary>True for busy, false for available again.</summary>
    public bool Busy { get; }
    /// <summary>The port the message arrived on.</summary>
    public string Port { get; }
    /// <summary>The router.</summary>
    public BacnetAddress Router { get; }
}

/// <summary>Result of starting one port.</summary>
/// <param name="Port">The port (data link name).</param>
/// <param name="Connected">True when the data link started.</param>
/// <param name="Error">The start failure, when not connected.</param>
public sealed record BacnetPortStartResult(string Port, bool Connected, Exception? Error);

/// <summary>No route is known to a remote network, and none was found with Who-Is-Router-To-Network.</summary>
public sealed class BacnetNoRouteException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    public BacnetNoRouteException(ushort network)
        : base($"No router to network {network} is known, and none answered Who-Is-Router-To-Network.")
    {
        Network = network;
    }

    /// <summary>The unreachable network.</summary>
    public ushort Network { get; }
}