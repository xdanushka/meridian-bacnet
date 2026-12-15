using System;

namespace Bacnet.Core;

/// <summary>Whether a frame was received or sent.</summary>
public enum BacnetFrameDirection
{
    /// <summary>Received from the data link.</summary>
    Received,
    /// <summary>Sent on the data link.</summary>
    Sent
}

/// <summary>
/// Sees every NPDU a network layer sends or receives, per port (for traffic capture, logging and
/// diagnostics). Called synchronously on the sending or receiving thread: keep it short.
/// </summary>
public interface IBacnetFrameObserver
{
    /// <summary>One frame.</summary>
    /// <param name="direction">Received or sent.</param>
    /// <param name="port">The port (data link name).</param>
    /// <param name="peer">The data-link address it came from or went to; an empty MAC on network 65535 for a broadcast.</param>
    /// <param name="npdu">The NPDU and APDU.</param>
    void OnFrame(BacnetFrameDirection direction, string port, BacnetAddress peer, ReadOnlyMemory<byte> npdu);
}