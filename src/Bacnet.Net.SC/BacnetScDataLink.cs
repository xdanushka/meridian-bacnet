using System.Threading;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using Bacnet.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.SC;

/// <summary>
/// BACnet/SC node data link connecting to a primary hub with optional failover and auto-reconnect.
/// </summary>
public sealed class BacnetScDataLink : IBacnetDataLink, IAsyncDisposable
{
    private readonly BacnetScOptions _options;
    private readonly ILogger _logger;
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private ClientWebSocket _webSocket = new();
    private CancellationTokenSource? _linkCts;
    private Task? _supervisorTask;
    private Task? _receiveTask;
    private Task? _heartbeatTask;
    private TaskCompletionSource? _initialConnectTcs;
    private ScConnectionState _state = ScConnectionState.Disconnected;
    private ushort _pendingConnectMessageId;
    private int _reconnectAttempt;

    public string Name => "BACnet/SC";

    public BacnetAddress LocalAddress { get; }

    public string PrimaryHubUri => _options.PrimaryHubUri;

    public string? FailoverHubUri => _options.FailoverHubUri;

    public string? ActiveHubUri { get; private set; }

    public ScHubRole? ActiveHubRole { get; private set; }

    public ScConnectionState ConnectionState
    {
        get
        {
            lock (_stateLock)
            {
                return _state;
            }
        }
    }

    public bool IsConnected
    {
        get
        {
            lock (_stateLock)
            {
                return _state == ScConnectionState.Connected && _webSocket.State == WebSocketState.Open;
            }
        }
    }

    public event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;

    public BacnetScDataLink(BacnetScOptions options, ILogger? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? NullLogger.Instance;
        if (_options.Vmac.Length != ScConstants.VmacLength)
        {
            throw new ArgumentException("BACnet/SC VMAC must be exactly 6 bytes", nameof(options));
        }

        LocalAddress = new BacnetAddress(0, _options.Vmac);
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (_stateLock)
        {
            if (_linkCts != null)
            {
                return;
            }

            _initialConnectTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _linkCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            SetStateLocked(ScConnectionState.Connecting);
        }

        _logger.LogInformation(
            "Starting BACnet/SC node (primary={PrimaryHub}, failover={FailoverHub}, VMAC={Vmac}, UUID={DeviceUuid})",
            _options.PrimaryHubUri,
            string.IsNullOrWhiteSpace(_options.FailoverHubUri) ? "(none)" : _options.FailoverHubUri,
            new ScVmac(_options.Vmac),
            _options.DeviceUuid);

        _supervisorTask = Task.Run(() => SupervisorLoopAsync(_linkCts.Token), _linkCts.Token);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_options.ConnectTimeout);

        try
        {
            await _initialConnectTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            lock (_stateLock)
            {
                if (_state != ScConnectionState.Connected && _state != ScConnectionState.Disconnecting)
                {
                    SetStateLocked(ScConnectionState.Reconnecting);
                }
            }

            _logger.LogWarning(
                "BACnet/SC could not connect to any configured hub within {Timeout}; supervisor will keep retrying.",
                _options.ConnectTimeout);
            return;
        }
        catch (Exception)
        {
            await StopInternalAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        return StopInternalAsync(cancellationToken);
    }

    public async Task SendAsync(
        BacnetAddress destination,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        EnsureConnected();
        ScVmac? destinationVmac = destination.MacLength >= ScConstants.VmacLength
            ? new ScVmac(destination.GetMacBytes().AsSpan(0, ScConstants.VmacLength))
            : null;

        var frame = ScMessage.CreateEncapsulatedNpdu(
            originating: null,
            destination: destinationVmac,
            payload).ToBytes();

        ClientWebSocket socket;
        lock (_stateLock)
        {
            socket = _webSocket;
        }

        await SendFrameAsync(socket, frame, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// WebSocket allows only one send at a time; application sends and heartbeats share this path.
    /// </summary>
    private async Task SendFrameAsync(ClientWebSocket socket, byte[] frame, CancellationToken cancellationToken)
    {
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await socket.SendAsync(frame, WebSocketMessageType.Binary, true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        return SendAsync(new BacnetAddress(0, ScVmac.Broadcast.ToArray()), payload, cancellationToken);
    }

    /// <summary>Stops the link and releases it.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0)
        {
            return;
        }
        await StopAsync().ConfigureAwait(false);
        _linkCts?.Dispose();
        _webSocket.Dispose();
    }
    private int _disposeState;
    /// <summary>Starts stopping the link and returns at once (S8: does not block); use <see cref="DisposeAsync"/> to wait.</summary>
    public void Dispose() => _ = DisposeAsync().AsTask();

    private async Task StopInternalAsync(CancellationToken cancellationToken)
    {
        Task? supervisorTask;
        CancellationTokenSource? linkCts;

        lock (_stateLock)
        {
            if (_state == ScConnectionState.Disconnected && _linkCts == null)
            {
                return;
            }

            SetStateLocked(ScConnectionState.Disconnecting);
            linkCts = _linkCts;
            supervisorTask = _supervisorTask;
            _linkCts = null;
            _supervisorTask = null;
            _initialConnectTcs?.TrySetCanceled();
            _initialConnectTcs = null;
        }

        if (linkCts != null)
        {
            await linkCts.CancelAsync().ConfigureAwait(false);
        }

        await CloseWebSocketGracefullyAsync(cancellationToken).ConfigureAwait(false);
        await WaitForBackgroundTaskAsync(_receiveTask, cancellationToken).ConfigureAwait(false);
        await WaitForBackgroundTaskAsync(_heartbeatTask, cancellationToken).ConfigureAwait(false);

        if (supervisorTask != null)
        {
            await WaitForBackgroundTaskAsync(supervisorTask, cancellationToken).ConfigureAwait(false);
        }

        linkCts?.Dispose();

        lock (_stateLock)
        {
            ActiveHubUri = null;
            ActiveHubRole = null;
            _receiveTask = null;
            _heartbeatTask = null;
            SetStateLocked(ScConnectionState.Disconnected);
        }
    }

    private async Task SupervisorLoopAsync(CancellationToken linkToken)
    {
        var hasConnectedOnce = false;

        try
        {
            while (!linkToken.IsCancellationRequested)
            {
                var connectedThisCycle = false;

                foreach (var candidate in ScHubConnectionPlan.GetCandidates(_options.PrimaryHubUri, _options.FailoverHubUri))
                {
                    if (linkToken.IsCancellationRequested)
                    {
                        return;
                    }

                    if (await TryRunHubSessionAsync(candidate, linkToken).ConfigureAwait(false))
                    {
                        connectedThisCycle = true;
                        hasConnectedOnce = true;
                        _reconnectAttempt = 0;
                        break;
                    }
                }

                if (!hasConnectedOnce)
                {
                    if (linkToken.IsCancellationRequested)
                    {
                        return;
                    }

                    _reconnectAttempt++;
                    var initialDelay = ScHubConnectionPlan.ComputeReconnectDelay(
                        _reconnectAttempt,
                        _options.ReconnectInterval,
                        _options.MaxReconnectDelay);

                    _logger.LogInformation(
                        "BACnet/SC initial connect attempt {Attempt} scheduled in {DelaySeconds:0.#}s (primary then failover).",
                        _reconnectAttempt,
                        initialDelay.TotalSeconds);

                    SetState(ScConnectionState.Reconnecting);
                    if (initialDelay > TimeSpan.Zero)
                    {
                        await Task.Delay(initialDelay, linkToken).ConfigureAwait(false);
                    }

                    continue;
                }

                if (linkToken.IsCancellationRequested || !ShouldAutoReconnect())
                {
                    return;
                }

                if (!connectedThisCycle)
                {
                    _reconnectAttempt++;
                    var delay = ScHubConnectionPlan.ComputeReconnectDelay(
                        _reconnectAttempt,
                        _options.ReconnectInterval,
                        _options.MaxReconnectDelay);

                    _logger.LogInformation(
                        "BACnet/SC reconnect attempt {Attempt} scheduled in {DelaySeconds:0.#}s (primary then failover).",
                        _reconnectAttempt,
                        delay.TotalSeconds);

                    SetState(ScConnectionState.Reconnecting);
                    if (delay > TimeSpan.Zero)
                    {
                        await Task.Delay(delay, linkToken).ConfigureAwait(false);
                    }
                }
                else
                {
                    _logger.LogInformation(
                        "BACnet/SC hub session ended; reconnecting via primary/failover order.");
                    SetState(ScConnectionState.Reconnecting);
                }
            }
        }
        catch (OperationCanceledException) when (linkToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BACnet/SC supervisor loop terminated unexpectedly.");
            _initialConnectTcs?.TrySetException(ex);
        }
    }

    private bool ShouldAutoReconnect()
    {
        lock (_stateLock)
        {
            return _options.EnableAutoReconnect && _state != ScConnectionState.Disconnecting;
        }
    }

    private async Task<bool> TryRunHubSessionAsync(ScHubCandidate candidate, CancellationToken linkToken)
    {
        if (linkToken.IsCancellationRequested)
        {
            return false;
        }

        SetState(ScConnectionState.Connecting);

        _logger.LogInformation(
            "Connecting BACnet/SC node to {Role} hub {HubUri}",
            candidate.Role,
            candidate.Uri);

        var webSocket = new ClientWebSocket();
        ConfigureTls(webSocket);
        webSocket.Options.AddSubProtocol(ScConstants.HubSubProtocol);

        try
        {
            using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(linkToken);
            connectTimeout.CancelAfter(_options.ConnectTimeout);

            await webSocket.ConnectAsync(new Uri(candidate.Uri), connectTimeout.Token).ConfigureAwait(false);
            _logger.LogDebug("BACnet/SC WebSocket established to {HubUri}", candidate.Uri);

            var connectRequest = ScMessage.CreateConnectRequest(
                new ScVmac(_options.Vmac),
                _options.DeviceUuid,
                _options.MaxBvlcLength,
                _options.MaxNpduLength);
            _pendingConnectMessageId = connectRequest.MessageId;

            await webSocket.SendAsync(
                connectRequest.ToBytes(),
                WebSocketMessageType.Binary,
                endOfMessage: true,
                connectTimeout.Token).ConfigureAwait(false);

            if (!await WaitForConnectAcceptAsync(webSocket, connectTimeout.Token).ConfigureAwait(false))
            {
                _logger.LogWarning(
                    "BACnet/SC {Role} hub {HubUri} did not accept the connection.",
                    candidate.Role,
                    candidate.Uri);
                return false;
            }

            lock (_stateLock)
            {
                _webSocket.Dispose();
                _webSocket = webSocket;
                ActiveHubUri = candidate.Uri;
                ActiveHubRole = candidate.Role;
                SetStateLocked(ScConnectionState.Connected);
            }

            _logger.LogInformation(
                "BACnet/SC {Role} hub accepted connection at {HubUri} for VMAC {Vmac}",
                candidate.Role,
                candidate.Uri,
                new ScVmac(_options.Vmac));

            _initialConnectTcs?.TrySetResult();

            using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(linkToken);
            _receiveTask = Task.Run(() => ReceiveLoopAsync(sessionCts.Token), sessionCts.Token);
            _heartbeatTask = Task.Run(() => HeartbeatLoopAsync(sessionCts.Token), sessionCts.Token);

            await Task.WhenAny(_receiveTask, _heartbeatTask).ConfigureAwait(false);
            await sessionCts.CancelAsync().ConfigureAwait(false);
            await WaitForBackgroundTaskAsync(_receiveTask, linkToken).ConfigureAwait(false);
            await WaitForBackgroundTaskAsync(_heartbeatTask, linkToken).ConfigureAwait(false);

            return true;
        }
        catch (OperationCanceledException) when (linkToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "BACnet/SC connection to {Role} hub {HubUri} failed.",
                candidate.Role,
                candidate.Uri);
            return false;
        }
        finally
        {
            try
            {
                if (!ReferenceEquals(webSocket, _webSocket))
                {
                    if (webSocket.State == WebSocketState.Open)
                    {
                        await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "session ended", CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                }
            }
            catch (WebSocketException)
            {
                // Ignore shutdown races.
            }
            finally
            {
                if (!ReferenceEquals(webSocket, _webSocket))
                {
                    webSocket.Dispose();
                }
            }

            lock (_stateLock)
            {
                if (ReferenceEquals(_webSocket, webSocket))
                {
                    ActiveHubUri = null;
                    ActiveHubRole = null;
                    if (_state == ScConnectionState.Connected)
                    {
                        SetStateLocked(ScConnectionState.Disconnected);
                    }
                }
            }

            _logger.LogWarning(
                "BACnet/SC data link disconnected from {Role} hub {HubUri}",
                candidate.Role,
                candidate.Uri);
        }
    }

    private async Task CloseWebSocketGracefullyAsync(CancellationToken cancellationToken)
    {
        ClientWebSocket socket;
        lock (_stateLock)
        {
            socket = _webSocket;
        }

        if (socket.State != WebSocketState.Open)
        {
            return;
        }

        try
        {
            using var closeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            closeTimeout.CancelAfter(TimeSpan.FromSeconds(2));

            var disconnect = ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectRequest).ToBytes();
            await SendFrameAsync(socket, disconnect, closeTimeout.Token).ConfigureAwait(false);
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "shutdown", closeTimeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown requested.
        }
        catch (WebSocketException)
        {
            // Ignore shutdown races.
        }
    }

    private void ConfigureTls(ClientWebSocket webSocket)
    {
        ScTlsConfigurator.Configure(webSocket, _options, _logger);
    }

    private async Task<bool> WaitForConnectAcceptAsync(ClientWebSocket webSocket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        while (webSocket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            var result = await webSocket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return false;
            }

            if (!ScMessage.TryParse(buffer.AsSpan(0, result.Count), out var message, out _))
            {
                continue;
            }

            if (message.Function == ScMessageFunction.ConnectAccept &&
                message.MessageId == _pendingConnectMessageId)
            {
                return true;
            }

            if (message.Function == ScMessageFunction.BvlcResult &&
                ScBvlcResultPayload.TryParse(message.Payload.Span, out var bvlcResult) &&
                bvlcResult.IsNak)
            {
                throw new InvalidOperationException(
                    $"BACnet/SC hub rejected connection: class={bvlcResult.ErrorClass} code={bvlcResult.ErrorCode}");
            }
        }

        return false;
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];

        while (!cancellationToken.IsCancellationRequested)
        {
            ClientWebSocket socket;
            lock (_stateLock)
            {
                socket = _webSocket;
            }

            if (socket.State != WebSocketState.Open)
            {
                break;
            }

            try
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    if (result.Count > 0)
                    {
                        ms.Write(buffer, 0, result.Count);
                    }
                }
                while (!result.EndOfMessage);

                if (ms.Length == 0)
                {
                    continue;
                }

                HandleIncomingFrame(ms.ToArray());
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (WebSocketException ex)
            {
                _logger.LogDebug(ex, "BACnet/SC receive loop ended for hub {HubUri}", ActiveHubUri);
                break;
            }
        }
    }

    private async Task HeartbeatLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            ClientWebSocket socket;
            lock (_stateLock)
            {
                socket = _webSocket;
            }

            if (socket.State != WebSocketState.Open)
            {
                break;
            }

            try
            {
                await Task.Delay(_options.HeartbeatInterval, cancellationToken).ConfigureAwait(false);
                var heartbeat = ScMessage.CreateConnectionLevel(ScMessageFunction.HeartbeatRequest).ToBytes();
                await SendFrameAsync(socket, heartbeat, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (WebSocketException)
            {
                break;
            }
        }
    }

    private void HandleIncomingFrame(byte[] frame)
    {
        if (!ScMessage.TryParse(frame, out var message, out _))
        {
            return;
        }

        switch (message.Function)
        {
            case ScMessageFunction.EncapsulatedNpdu:
                var sourceVmac = message.Originating ?? new ScVmac(_options.Vmac);
                var sourceAddress = new BacnetAddress(0, sourceVmac.ToArray());
                MessageReceived?.Invoke(this, new BacnetMessageReceivedEventArgs(sourceAddress, message.Payload));
                break;

            case ScMessageFunction.DisconnectRequest:
                _ = AcknowledgeDisconnectAsync(message.MessageId);
                break;

            case ScMessageFunction.HeartbeatAck:
            case ScMessageFunction.ConnectAccept:
                break;
        }
    }

    private async Task AcknowledgeDisconnectAsync(ushort messageId)
    {
        ClientWebSocket socket;
        lock (_stateLock)
        {
            socket = _webSocket;
        }

        _logger.LogInformation("BACnet/SC hub {HubUri} requested disconnect.", ActiveHubUri);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var ack = ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectAck, messageId: messageId).ToBytes();
            await SendFrameAsync(socket, ack, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            // The hub closes the connection anyway.
        }
    }

    private void EnsureConnected()
    {
        lock (_stateLock)
        {
            if (_state != ScConnectionState.Connected || _webSocket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("BACnet/SC data link is not connected");
            }
        }
    }

    private void SetState(ScConnectionState state)
    {
        lock (_stateLock)
        {
            SetStateLocked(state);
        }
    }

    private void SetStateLocked(ScConnectionState state)
    {
        _state = state;
    }

    private static async Task WaitForBackgroundTaskAsync(Task? task, CancellationToken cancellationToken)
    {
        if (task == null)
        {
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await task.WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Background loop did not finish in time.
        }
    }
}
