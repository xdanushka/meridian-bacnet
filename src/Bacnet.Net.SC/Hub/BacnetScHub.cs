using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.SC.Hub;

/// <summary>
/// BACnet/SC hub function (ASHRAE 135 Annex AB.5.3). Accepts node connections and forwards
/// unicast and broadcast BVLC messages between them.
/// </summary>
public sealed class BacnetScHub : IScHub
{
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, ScHubSession> _sessions = new(StringComparer.Ordinal);
    private volatile IScFrameObserver? _frameObserver;
    private volatile bool _shuttingDown;
    private int _pendingHandshakes;

    public BacnetScHub(BacnetScHubOptions options, ILogger<BacnetScHub>? logger = null, ILoggerFactory? loggerFactory = null)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = (ILogger?)logger ?? loggerFactory?.CreateLogger<BacnetScHub>() ?? NullLogger<BacnetScHub>.Instance;
        StartedAtUtc = DateTime.UtcNow;
        _logger.LogInformation(
            "BACnet/SC hub function initialized: VMAC {HubVmac}, UUID {HubUuid}, connect timeout {ConnectTimeout}s, heartbeat timeout {HeartbeatTimeout}s, max connections {MaxConnections}",
            Options.HubDeviceVmac,
            Options.HubDeviceUuid,
            Options.ConnectWaitTimeout.TotalSeconds,
            Options.AcceptingHeartbeatTimeout.TotalSeconds,
            Options.MaxConnections);
    }

    public event EventHandler<ScHubNodeEventArgs>? NodeConnected;
    public event EventHandler<ScHubNodeEventArgs>? NodeDisconnected;
    public event EventHandler<ScHubConnectionRejectedEventArgs>? ConnectionRejected;

    /// <summary>Live options. Timeouts and limits can be changed while the hub runs.</summary>
    public BacnetScHubOptions Options { get; }

    public DateTime StartedAtUtc { get; }

    public bool IsShuttingDown => _shuttingDown;

    public IScFrameObserver? FrameObserver
    {
        get => _frameObserver;
        set => _frameObserver = value;
    }

    public IReadOnlyCollection<ScHubNodeEventArgs> ConnectedNodes =>
        Registry.Snapshot
            .Where(s => s.PeerVmac.HasValue && s.PeerDeviceUuid.HasValue)
            .Select(s => new ScHubNodeEventArgs
            {
                Vmac = s.PeerVmac!.Value,
                DeviceUuid = s.PeerDeviceUuid!.Value,
                SessionId = s.SessionId,
                RemoteEndPoint = s.RemoteEndPoint
            })
            .ToArray();

    public int SessionCount => _sessions.Count;

    public int ConnectedCount => Registry.Count;

    public int PendingHandshakeCount => Volatile.Read(ref _pendingHandshakes);

    internal ScHubSessionRegistry Registry { get; } = new();

    internal ScHubCounters Counters { get; } = new();

    public Task HandleConnectionAsync(WebSocket webSocket, CancellationToken cancellationToken = default) =>
        HandleConnectionAsync(webSocket, null, cancellationToken);

    public async Task HandleConnectionAsync(
        WebSocket webSocket,
        ScHubConnectionInfo? connectionInfo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(webSocket);
        connectionInfo ??= new ScHubConnectionInfo(null);

        if (_shuttingDown)
        {
            await CloseImmediatelyAsync(webSocket, WebSocketCloseStatus.EndpointUnavailable, "Hub is shutting down.")
                .ConfigureAwait(false);
            return;
        }

        if (Volatile.Read(ref _pendingHandshakes) >= Math.Max(1, Options.MaxPendingHandshakes))
        {
            Counters.IncrementRejected();
            _logger.LogWarning(
                "Refusing WebSocket from {RemoteEndPoint}: {Pending} handshakes already pending.",
                connectionInfo.RemoteEndPoint,
                PendingHandshakeCount);
            await CloseImmediatelyAsync(webSocket, (WebSocketCloseStatus)1013, "Too many pending handshakes.")
                .ConfigureAwait(false);
            return;
        }

        var session = new ScHubSession(this, webSocket, connectionInfo, _logger);
        Interlocked.Increment(ref _pendingHandshakes);
        Counters.IncrementAccepted();
        _sessions[session.SessionId] = session;
        try
        {
            await session.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sessions.TryRemove(session.SessionId, out _);
        }
    }

    public IReadOnlyList<ScHubSessionInfo> GetSessions() =>
        _sessions.Values.Select(s => s.GetInfo()).ToArray();

    public ScHubSessionInfo? GetSession(string sessionId) =>
        _sessions.TryGetValue(sessionId, out var session) ? session.GetInfo() : null;

    public ScHubStatistics GetStatistics() => Counters.ToStatistics(StartedAtUtc, ConnectedCount, PendingHandshakeCount);

    public async Task<bool> DisconnectSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            return false;
        }

        _logger.LogInformation("Disconnecting session {SessionId} (VMAC {Vmac}) on administrator request.", sessionId, session.PeerVmac);
        await session.TerminateAsync(ScDisconnectReason.AdministrativeDisconnect, sendDisconnectRequest: true)
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Stops accepting connections and sends Disconnect-Request to every node so they can
    /// switch to their failover hub without waiting for a timeout.
    /// </summary>
    public async Task ShutdownAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        _shuttingDown = true;
        var sessions = _sessions.Values.ToArray();
        if (sessions.Length == 0)
        {
            return;
        }

        _logger.LogInformation("Hub shutting down: disconnecting {Count} session(s).", sessions.Length);
        var tasks = sessions.Select(s => s.TerminateAsync(ScDisconnectReason.HubShutdown, sendDisconnectRequest: true));
        try
        {
            await Task.WhenAll(tasks).WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("Hub shutdown timed out with {Count} session(s) still open.", _sessions.Count);
        }
    }

    internal void Forward(ScHubSession sender, ScMessage message)
    {
        if (sender.PeerVmac is not { } senderVmac)
        {
            return;
        }

        if (message.IsBroadcast)
        {
            Counters.IncrementBroadcastsReceived();
            var frame = message.WithAddresses(senderVmac, ScVmac.Broadcast).ToBytes();
            var delivered = 0;
            foreach (var target in Registry.Snapshot)
            {
                if (ReferenceEquals(target, sender) || target.State != ScPeerConnectionState.Connected)
                {
                    continue;
                }

                if (frame.Length > target.PeerMaxBvlcLength && target.PeerMaxBvlcLength != 0)
                {
                    target.CountOversizeForPeer();
                    continue;
                }

                if (target.TryEnqueue(frame))
                {
                    delivered++;
                }
            }

            Counters.AddBroadcastDeliveries(delivered);
            return;
        }

        var destination = message.Destination!.Value;
        if (!Registry.TryGetByVmac(destination, out var unicastTarget) ||
            unicastTarget == null ||
            ReferenceEquals(unicastTarget, sender))
        {
            Counters.IncrementUndeliverable();
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Dropping {Function} from {Sender} to {Destination}: destination not connected.",
                    message.Function, senderVmac, destination);
            }

            return;
        }

        var unicastFrame = message.WithAddresses(senderVmac, null).ToBytes();
        if (unicastFrame.Length > unicastTarget.PeerMaxBvlcLength && unicastTarget.PeerMaxBvlcLength != 0)
        {
            unicastTarget.CountOversizeForPeer();
            return;
        }

        if (unicastTarget.TryEnqueue(unicastFrame))
        {
            Counters.IncrementUnicastForwarded();
        }
    }

    internal void NotifyFrame(ScFrameDirection direction, ScHubSession session, byte[] frame)
    {
        var observer = _frameObserver;
        if (observer == null)
        {
            return;
        }

        try
        {
            observer.OnFrame(new ScFrameEvent(DateTime.UtcNow, direction, session.SessionId, session.PeerVmac, session.RemoteEndPoint, frame));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Frame observer threw an exception.");
        }
    }

    internal void OnHandshakeFinished() => Interlocked.Decrement(ref _pendingHandshakes);

    internal void OnSessionConnected(ScHubSession session)
    {
        Counters.IncrementHandshakesCompleted();
        Raise(NodeConnected, new ScHubNodeEventArgs
        {
            Vmac = session.PeerVmac!.Value,
            DeviceUuid = session.PeerDeviceUuid!.Value,
            SessionId = session.SessionId,
            RemoteEndPoint = session.RemoteEndPoint,
            Session = session.GetInfo()
        });
    }

    internal void OnSessionDisconnected(ScHubSession session, ScDisconnectReason reason, string? details)
    {
        Raise(NodeDisconnected, new ScHubNodeEventArgs
        {
            Vmac = session.PeerVmac!.Value,
            DeviceUuid = session.PeerDeviceUuid!.Value,
            SessionId = session.SessionId,
            RemoteEndPoint = session.RemoteEndPoint,
            Reason = reason,
            Details = details,
            Session = session.GetInfo()
        });
    }

    internal void RaiseRejected(ScHubSession session, ScDisconnectReason reason, string? details, ScVmac? vmac, Guid? uuid)
    {
        Counters.IncrementRejected();
        var info = session.GetInfo();
        Raise(ConnectionRejected, new ScHubConnectionRejectedEventArgs
        {
            SessionId = session.SessionId,
            RemoteEndPoint = session.RemoteEndPoint,
            Vmac = vmac,
            DeviceUuid = uuid,
            Reason = reason,
            Details = details,
            ClientCertificateSubject = info.ClientCertificateSubject
        });
    }

    private void Raise<T>(EventHandler<T>? handler, T args)
    {
        if (handler == null)
        {
            return;
        }

        try
        {
            handler(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hub event handler threw an exception.");
        }
    }

    private static async Task CloseImmediatelyAsync(WebSocket webSocket, WebSocketCloseStatus status, string description)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await webSocket.CloseAsync(status, description, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            webSocket.Abort();
        }
    }
}

internal sealed class ScHubCounters
{
    private long _accepted;
    private long _handshakes;
    private long _rejected;
    private long _framesReceived;
    private long _framesSent;
    private long _bytesReceived;
    private long _bytesSent;
    private long _unicast;
    private long _broadcasts;
    private long _broadcastDeliveries;
    private long _undeliverable;
    private long _dropped;
    private long _invalid;
    private long _oversize;
    private long _naks;

    public void IncrementAccepted() => Interlocked.Increment(ref _accepted);
    public void IncrementHandshakesCompleted() => Interlocked.Increment(ref _handshakes);
    public void IncrementRejected() => Interlocked.Increment(ref _rejected);

    public void AddReceived(int bytes)
    {
        Interlocked.Increment(ref _framesReceived);
        Interlocked.Add(ref _bytesReceived, bytes);
    }

    public void AddSent(int bytes)
    {
        Interlocked.Increment(ref _framesSent);
        Interlocked.Add(ref _bytesSent, bytes);
    }

    public void IncrementUnicastForwarded() => Interlocked.Increment(ref _unicast);
    public void IncrementBroadcastsReceived() => Interlocked.Increment(ref _broadcasts);
    public void AddBroadcastDeliveries(int count) => Interlocked.Add(ref _broadcastDeliveries, count);
    public void IncrementUndeliverable() => Interlocked.Increment(ref _undeliverable);
    public void IncrementFramesDropped() => Interlocked.Increment(ref _dropped);
    public void IncrementInvalidFrames() => Interlocked.Increment(ref _invalid);
    public void IncrementOversizeFrames() => Interlocked.Increment(ref _oversize);
    public void IncrementNaksSent() => Interlocked.Increment(ref _naks);

    public ScHubStatistics ToStatistics(DateTime startedAtUtc, int connected, int pending) => new()
    {
        StartedAtUtc = startedAtUtc,
        ConnectedNodes = connected,
        PendingHandshakes = pending,
        WebSocketsAccepted = Interlocked.Read(ref _accepted),
        HandshakesCompleted = Interlocked.Read(ref _handshakes),
        ConnectionsRejected = Interlocked.Read(ref _rejected),
        FramesReceived = Interlocked.Read(ref _framesReceived),
        FramesSent = Interlocked.Read(ref _framesSent),
        BytesReceived = Interlocked.Read(ref _bytesReceived),
        BytesSent = Interlocked.Read(ref _bytesSent),
        UnicastForwarded = Interlocked.Read(ref _unicast),
        BroadcastsReceived = Interlocked.Read(ref _broadcasts),
        BroadcastDeliveries = Interlocked.Read(ref _broadcastDeliveries),
        Undeliverable = Interlocked.Read(ref _undeliverable),
        FramesDropped = Interlocked.Read(ref _dropped),
        InvalidFrames = Interlocked.Read(ref _invalid),
        OversizeFrames = Interlocked.Read(ref _oversize),
        NaksSent = Interlocked.Read(ref _naks)
    };
}
