using System.Net.WebSockets;

namespace Bacnet.Net.SC.Hub;

public interface IScHub
{
    event EventHandler<ScHubNodeEventArgs>? NodeConnected;
    event EventHandler<ScHubNodeEventArgs>? NodeDisconnected;
    event EventHandler<ScHubConnectionRejectedEventArgs>? ConnectionRejected;

    IReadOnlyCollection<ScHubNodeEventArgs> ConnectedNodes { get; }

    /// <summary>Number of sessions, connected or still in handshake.</summary>
    int SessionCount { get; }

    /// <summary>Number of sessions that completed the handshake.</summary>
    int ConnectedCount { get; }

    /// <summary>Number of sessions waiting for a Connect-Request.</summary>
    int PendingHandshakeCount { get; }

    IScFrameObserver? FrameObserver { get; set; }

    Task HandleConnectionAsync(WebSocket webSocket, CancellationToken cancellationToken = default);

    Task HandleConnectionAsync(WebSocket webSocket, ScHubConnectionInfo? connectionInfo, CancellationToken cancellationToken = default);

    IReadOnlyList<ScHubSessionInfo> GetSessions();

    ScHubStatistics GetStatistics();

    Task<bool> DisconnectSessionAsync(string sessionId, CancellationToken cancellationToken = default);

    Task ShutdownAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
}
