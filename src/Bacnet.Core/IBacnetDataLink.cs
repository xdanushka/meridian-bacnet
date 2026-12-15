using System;
using System.Threading;
using System.Threading.Tasks;

namespace Bacnet.Core;

/// <summary>
/// Event arguments for a successfully received BACnet message from a data link.
/// The payload contains the NPDU (Network Protocol Data Unit) and APDU (Application Protocol Data Unit),
/// but the Data Link header (e.g. MS/TP frame or BVLC) has already been stripped.
/// </summary>
public sealed class BacnetMessageReceivedEventArgs : EventArgs
{
    /// <summary>
    /// The local MAC address of the sender (e.g. 1 byte for MS/TP, 6 bytes for BACnet/IP).
    /// </summary>
    public BacnetAddress SourceAddress { get; }

    /// <summary>
    /// The NPDU + APDU bytes.
    /// </summary>
    public ReadOnlyMemory<byte> Payload { get; }

    /// <summary>
    /// Name of the <see cref="IBacnetDataLink"/> that received this message, when forwarded by a link manager.
    /// </summary>
    public string? DataLinkName { get; }

    public BacnetMessageReceivedEventArgs(
        BacnetAddress sourceAddress,
        ReadOnlyMemory<byte> payload,
        string? dataLinkName = null)
    {
        SourceAddress = sourceAddress;
        Payload = payload;
        DataLinkName = dataLinkName;
    }
}

/// <summary>
/// Represents an abstract BACnet data link layer (e.g., BACnet/IP, MS/TP, BACnet/SC).
/// This interface decouples the network routing and application logic from the physical/virtual transport medium.
/// </summary>
public interface IBacnetDataLink : IDisposable
{
    /// <summary>
    /// Returns a human-readable name for the data link (e.g., "IPv4", "MSTP", "SecureConnect").
    /// </summary>
    string Name { get; }

    /// <summary>
    /// The MAC address of the local device on this specific data link.
    /// </summary>
    BacnetAddress LocalAddress { get; }

    /// <summary>
    /// Starts the data link listener.
    /// </summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the data link listener and cleans up resources.
    /// </summary>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an NPDU+APDU payload to a specific destination MAC address on this local network.
    /// </summary>
    Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Broadcasts an NPDU+APDU payload to all devices on this local data link.
    /// </summary>
    Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fired when a valid BACnet NPDU+APDU payload is received from the transport.
    /// </summary>
    event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;

    /// <summary>
    /// Whether the data link is currently operational for send/receive.
    /// </summary>
    bool IsConnected { get; }
}
