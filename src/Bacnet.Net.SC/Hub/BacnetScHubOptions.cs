using System.Security.Cryptography.X509Certificates;

namespace Bacnet.Net.SC.Hub;

/// <summary>
/// Hub function settings. The hub reads these values when it needs them, so changing
/// timeouts and limits on a running hub affects new and existing sessions without a restart.
/// </summary>
public sealed class BacnetScHubOptions
{
    public ScVmac HubDeviceVmac { get; set; } = new(0x00, 0x00, 0x00, 0x00, 0x00, 0x01);
    public Guid HubDeviceUuid { get; set; } = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public ushort MaxBvlcLengthAccepted { get; set; } = ScConstants.DefaultMaxBvlcLength;
    public ushort MaxNpduLengthAccepted { get; set; } = ScConstants.DefaultMaxNpduLength;

    /// <summary>Time a new WebSocket has to send its Connect-Request.</summary>
    public TimeSpan ConnectWaitTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>A connected node is dropped when nothing is received from it for this long.</summary>
    public TimeSpan AcceptingHeartbeatTimeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Time to wait for a Disconnect-ACK after the hub sends a Disconnect-Request.</summary>
    public TimeSpan DisconnectWaitTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Maximum number of connected nodes. Further Connect-Requests are refused.</summary>
    public int MaxConnections { get; set; } = 2000;

    /// <summary>Maximum number of WebSockets waiting for their Connect-Request at the same time.</summary>
    public int MaxPendingHandshakes { get; set; } = 256;

    /// <summary>Outbound frames buffered per session. When full, new frames for that node are dropped.</summary>
    public int SendQueueCapacity { get; set; } = 1024;

    /// <summary>A node whose send queue stays full for this long is disconnected.</summary>
    public TimeSpan SlowConsumerTimeout { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>Transport details of an accepted WebSocket, supplied by the host.</summary>
public sealed record ScHubConnectionInfo(
    string? RemoteEndPoint,
    string? LocalEndPoint = null,
    X509Certificate2? ClientCertificate = null);

/// <summary>Why a hub session ended or was refused.</summary>
public enum ScDisconnectReason
{
    None = 0,
    ClosedByPeer,
    DisconnectRequested,
    HandshakeTimeout,
    HeartbeatTimeout,
    ProtocolError,
    DuplicateVmac,
    Replaced,
    ConnectionLimit,
    SlowConsumer,
    AdministrativeDisconnect,
    HubShutdown,
    TransportError
}

public sealed class ScHubNodeEventArgs : EventArgs
{
    public required ScVmac Vmac { get; init; }
    public required Guid DeviceUuid { get; init; }
    public string SessionId { get; init; } = string.Empty;
    public string? RemoteEndPoint { get; init; }
    public ScDisconnectReason Reason { get; init; }
    public string? Details { get; init; }
    public ScHubSessionInfo? Session { get; init; }
}

/// <summary>Raised when a WebSocket ends before a node completed the handshake.</summary>
public sealed class ScHubConnectionRejectedEventArgs : EventArgs
{
    public required string SessionId { get; init; }
    public string? RemoteEndPoint { get; init; }
    public ScVmac? Vmac { get; init; }
    public Guid? DeviceUuid { get; init; }
    public required ScDisconnectReason Reason { get; init; }
    public string? Details { get; init; }
    public string? ClientCertificateSubject { get; init; }
}

/// <summary>Point-in-time view of one hub session.</summary>
public sealed record ScHubSessionInfo
{
    public required string SessionId { get; init; }
    public required ScPeerConnectionState State { get; init; }
    public ScVmac? Vmac { get; init; }
    public Guid? DeviceUuid { get; init; }
    public string? RemoteEndPoint { get; init; }
    public string? ClientCertificateSubject { get; init; }
    public string? ClientCertificateThumbprint { get; init; }
    public DateTime? ClientCertificateNotAfterUtc { get; init; }
    public DateTime AcceptedAtUtc { get; init; }
    public DateTime? ConnectedAtUtc { get; init; }
    public DateTime LastActivityUtc { get; init; }
    public ushort PeerMaxBvlcLength { get; init; }
    public ushort PeerMaxNpduLength { get; init; }
    public long FramesReceived { get; init; }
    public long FramesSent { get; init; }
    public long BytesReceived { get; init; }
    public long BytesSent { get; init; }
    public long FramesDropped { get; init; }
    public int SendQueueLength { get; init; }
}

/// <summary>Hub-wide counters since start.</summary>
public sealed record ScHubStatistics
{
    public DateTime StartedAtUtc { get; init; }
    public int ConnectedNodes { get; init; }
    public int PendingHandshakes { get; init; }
    public long WebSocketsAccepted { get; init; }
    public long HandshakesCompleted { get; init; }
    public long ConnectionsRejected { get; init; }
    public long FramesReceived { get; init; }
    public long FramesSent { get; init; }
    public long BytesReceived { get; init; }
    public long BytesSent { get; init; }
    public long UnicastForwarded { get; init; }
    public long BroadcastsReceived { get; init; }
    public long BroadcastDeliveries { get; init; }
    public long Undeliverable { get; init; }
    public long FramesDropped { get; init; }
    public long InvalidFrames { get; init; }
    public long OversizeFrames { get; init; }
    public long NaksSent { get; init; }
}
