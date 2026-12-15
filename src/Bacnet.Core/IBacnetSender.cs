using System;
using System.Threading;
using System.Threading.Tasks;

namespace Bacnet.Core;

/// <summary>
/// Sends an APDU to a BACnet address. The network layer builds the NPDU (DNET/DADR, SNET/SADR,
/// hop count, priority, expecting-reply) and picks the data link and next hop, so callers only
/// deal with APDUs and final addresses.
/// </summary>
public interface IBacnetSender
{
    /// <summary>Sends <paramref name="apdu"/> to <paramref name="destination"/>.</summary>
    /// <param name="destination">
    /// The final address: network 0 and a MAC for a device on a directly connected network,
    /// network N and a MAC for a device behind a router, an empty MAC for a broadcast
    /// (network 0: local, N: remote, 65535: global).
    /// </param>
    /// <param name="apdu">The APDU only, without an NPDU.</param>
    /// <param name="options">Priority, expecting-reply and port choice.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    Task SendAsync(
        BacnetAddress destination,
        ReadOnlyMemory<byte> apdu,
        BacnetSendOptions options = default,
        CancellationToken cancellationToken = default);
}