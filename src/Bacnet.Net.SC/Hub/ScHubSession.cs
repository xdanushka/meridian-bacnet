using System.Net.WebSockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Bacnet.Net.SC.Hub;

/// <summary>
/// One WebSocket accepted by the hub function. Receives on the caller's task and sends
/// from a dedicated writer task fed by a bounded queue, so a slow node never blocks
/// the nodes that send to it and the WebSocket never sees concurrent sends.
/// </summary>
internal sealed class ScHubSession
{
    private const int ReceiveChunkSize = 4096;
    private static readonly TimeSpan CloseHandshakeTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DropWarningInterval = TimeSpan.FromSeconds(10);
    private const ushort ErrorClassResources = 5;
    private const ushort ErrorCodeOther = 0;

    private readonly BacnetScHub _hub;
    private readonly WebSocket _webSocket;
    private readonly ScHubConnectionInfo _info;
    private readonly ILogger _logger;
    private readonly Channel<byte[]> _outbound;
    private readonly CancellationTokenSource _sessionCts = new();
    private readonly TaskCompletionSource _disconnectAck = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _state = (int)ScPeerConnectionState.AwaitingRequest;
    private int _reason;
    private string? _reasonDetails;
    private int _terminateRequested;
    private int _handshakeFinished;
    private bool _announcedConnected;
    private long _lastActivityTicks;
    private long _framesReceived;
    private long _framesSent;
    private long _bytesReceived;
    private long _bytesSent;
    private long _framesDropped;
    private long _dropStreakStartTicks;
    private long _lastDropWarningTicks;

    public ScHubSession(BacnetScHub hub, WebSocket webSocket, ScHubConnectionInfo info, ILogger logger)
    {
        _hub = hub;
        _webSocket = webSocket;
        _info = info;
        _logger = logger;
        SessionId = Guid.NewGuid().ToString("N")[..12];
        AcceptedAtUtc = DateTime.UtcNow;
        _lastActivityTicks = AcceptedAtUtc.Ticks;

        var capacity = Math.Max(16, hub.Options.SendQueueCapacity);
        _outbound = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public string SessionId { get; }
    public ScVmac? PeerVmac { get; private set; }
    public Guid? PeerDeviceUuid { get; private set; }
    public ushort PeerMaxBvlcLength { get; private set; }
    public ushort PeerMaxNpduLength { get; private set; }
    public DateTime AcceptedAtUtc { get; }
    public DateTime? ConnectedAtUtc { get; private set; }
    public string? RemoteEndPoint => _info.RemoteEndPoint;
    public ScPeerConnectionState State => (ScPeerConnectionState)Volatile.Read(ref _state);
    public ScDisconnectReason Reason => (ScDisconnectReason)Volatile.Read(ref _reason);
    public Task Completion => _completion.Task;

    public ScHubSessionInfo GetInfo()
    {
        var certificate = _info.ClientCertificate;
        return new ScHubSessionInfo
        {
            SessionId = SessionId,
            State = State,
            Vmac = PeerVmac,
            DeviceUuid = PeerDeviceUuid,
            RemoteEndPoint = _info.RemoteEndPoint,
            ClientCertificateSubject = certificate?.Subject,
            ClientCertificateThumbprint = certificate?.Thumbprint,
            ClientCertificateNotAfterUtc = certificate?.NotAfter.ToUniversalTime(),
            AcceptedAtUtc = AcceptedAtUtc,
            ConnectedAtUtc = ConnectedAtUtc,
            LastActivityUtc = new DateTime(Interlocked.Read(ref _lastActivityTicks), DateTimeKind.Utc),
            PeerMaxBvlcLength = PeerMaxBvlcLength,
            PeerMaxNpduLength = PeerMaxNpduLength,
            FramesReceived = Interlocked.Read(ref _framesReceived),
            FramesSent = Interlocked.Read(ref _framesSent),
            BytesReceived = Interlocked.Read(ref _bytesReceived),
            BytesSent = Interlocked.Read(ref _bytesSent),
            FramesDropped = Interlocked.Read(ref _framesDropped),
            SendQueueLength = _outbound.Reader.CanCount ? _outbound.Reader.Count : 0
        };
    }

    public async Task RunAsync(CancellationToken requestAborted)
    {
        using var abortRegistration = requestAborted.Register(static state =>
        {
            var session = (ScHubSession)state!;
            session.SetReason(ScDisconnectReason.ClosedByPeer, "Connection aborted.");
            session.CancelSession();
        }, this);

        using var receiveCts = CancellationTokenSource.CreateLinkedTokenSource(_sessionCts.Token);
        var writerTask = Task.Run(WriterLoopAsync);
        var receiveBuffer = new byte[ReceiveChunkSize];
        using var frameBuffer = new MemoryStream();

        _logger.LogDebug(
            "[{SessionId}] WebSocket accepted from {RemoteEndPoint}, awaiting Connect-Request.",
            SessionId,
            _info.RemoteEndPoint);

        try
        {
            while (!_sessionCts.IsCancellationRequested)
            {
                var awaitingRequest = State == ScPeerConnectionState.AwaitingRequest;
                var timeout = awaitingRequest ? _hub.Options.ConnectWaitTimeout : _hub.Options.AcceptingHeartbeatTimeout;
                var deadline = DateTime.UtcNow + timeout;
                receiveCts.CancelAfter(timeout);

                ReceiveOutcome outcome;
                try
                {
                    outcome = await ReceiveFrameAsync(receiveBuffer, frameBuffer, receiveCts.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is OperationCanceledException or WebSocketException &&
                                           DateTime.UtcNow >= deadline - TimeSpan.FromMilliseconds(50) &&
                                           Volatile.Read(ref _terminateRequested) == 0)
                {
                    // Cancelling a WebSocket receive aborts the connection, which also fires
                    // RequestAborted; the timeout is the real cause, so it takes precedence.
                    if (awaitingRequest)
                    {
                        ForceReason(ScDisconnectReason.HandshakeTimeout, "No Connect-Request received in time.");
                    }
                    else
                    {
                        ForceReason(ScDisconnectReason.HeartbeatTimeout, $"Nothing received for {timeout.TotalSeconds:0}s.");
                    }

                    break;
                }

                if (outcome == ReceiveOutcome.Closed)
                {
                    SetReason(ScDisconnectReason.ClosedByPeer, "WebSocket closed by peer.");
                    break;
                }

                if (outcome == ReceiveOutcome.NotBinary)
                {
                    SetReason(ScDisconnectReason.ProtocolError, "Received a non-binary WebSocket message.");
                    break;
                }

                if (outcome == ReceiveOutcome.TooLarge)
                {
                    continue;
                }

                var frame = frameBuffer.ToArray();
                if (!ProcessFrame(frame))
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (_sessionCts.IsCancellationRequested)
        {
            SetReason(ScDisconnectReason.AdministrativeDisconnect, null);
        }
        catch (WebSocketException ex)
        {
            SetReason(ScDisconnectReason.TransportError, ex.Message);
            _logger.LogDebug(ex, "[{SessionId}] WebSocket error.", SessionId);
        }
        catch (Exception ex)
        {
            SetReason(ScDisconnectReason.TransportError, ex.Message);
            _logger.LogError(ex, "[{SessionId}] Unexpected error in hub session.", SessionId);
        }
        finally
        {
            await FinishAsync(writerTask).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ends the session from outside the receive loop. When <paramref name="sendDisconnectRequest"/>
    /// is true and the node is connected, the hub sends a Disconnect-Request and waits briefly for
    /// the Disconnect-ACK so the node can move to its failover hub immediately.
    /// </summary>
    public async Task TerminateAsync(ScDisconnectReason reason, bool sendDisconnectRequest, string? details = null)
    {
        if (Interlocked.Exchange(ref _terminateRequested, 1) != 0)
        {
            await WaitForCompletionAsync().ConfigureAwait(false);
            return;
        }

        SetReason(reason, details);

        if (sendDisconnectRequest && State == ScPeerConnectionState.Connected)
        {
            var request = ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectRequest);
            if (TryEnqueue(request.ToBytes(), isControl: true))
            {
                try
                {
                    await _disconnectAck.Task.WaitAsync(_hub.Options.DisconnectWaitTimeout).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    _logger.LogDebug("[{SessionId}] No Disconnect-ACK received.", SessionId);
                }
            }
        }

        CancelSession();
        await WaitForCompletionAsync().ConfigureAwait(false);
    }

    /// <summary>Queues a frame for this node. Never blocks; returns false when the frame was dropped.</summary>
    public bool TryEnqueue(byte[] frame, bool isControl = false)
    {
        if (_outbound.Writer.TryWrite(frame))
        {
            if (Interlocked.Read(ref _dropStreakStartTicks) != 0)
            {
                Interlocked.Exchange(ref _dropStreakStartTicks, 0);
            }

            return true;
        }

        if (State is ScPeerConnectionState.Disconnecting or ScPeerConnectionState.Idle)
        {
            return false;
        }

        Interlocked.Increment(ref _framesDropped);
        _hub.Counters.IncrementFramesDropped();

        var now = DateTime.UtcNow.Ticks;
        var streakStart = Interlocked.CompareExchange(ref _dropStreakStartTicks, now, 0);
        var lastWarning = Interlocked.Read(ref _lastDropWarningTicks);
        if (now - lastWarning > DropWarningInterval.Ticks &&
            Interlocked.CompareExchange(ref _lastDropWarningTicks, now, lastWarning) == lastWarning)
        {
            _logger.LogWarning(
                "[{SessionId}] Send queue full for VMAC {Vmac}; dropping {Kind} frames ({Dropped} dropped so far).",
                SessionId,
                PeerVmac,
                isControl ? "control" : "data",
                Interlocked.Read(ref _framesDropped));
        }

        if (streakStart != 0 && now - streakStart > _hub.Options.SlowConsumerTimeout.Ticks)
        {
            _ = TerminateAsync(
                ScDisconnectReason.SlowConsumer,
                sendDisconnectRequest: false,
                $"Send queue stayed full for more than {_hub.Options.SlowConsumerTimeout.TotalSeconds:0}s.");
        }

        return false;
    }

    /// <summary>Counts a frame that was not forwarded because it exceeds this node's Max-BVLC-Length.</summary>
    public void CountOversizeForPeer()
    {
        Interlocked.Increment(ref _framesDropped);
        _hub.Counters.IncrementFramesDropped();
    }

    private async Task WaitForCompletionAsync()
    {
        try
        {
            await _completion.Task.WaitAsync(_hub.Options.DisconnectWaitTimeout + CloseHandshakeTimeout + CloseHandshakeTimeout)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _webSocket.Abort();
        }
    }

    private void CancelSession()
    {
        try
        {
            _sessionCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Session already finished.
        }
    }

    private void SetReason(ScDisconnectReason reason, string? details)
    {
        if (Interlocked.CompareExchange(ref _reason, (int)reason, (int)ScDisconnectReason.None) == (int)ScDisconnectReason.None)
        {
            _reasonDetails = details;
        }
    }

    private void ForceReason(ScDisconnectReason reason, string? details)
    {
        Volatile.Write(ref _reason, (int)reason);
        _reasonDetails = details;
    }

    private async Task<ReceiveOutcome> ReceiveFrameAsync(byte[] buffer, MemoryStream frame, CancellationToken cancellationToken)
    {
        frame.SetLength(0);
        var limit = _hub.Options.MaxBvlcLengthAccepted;
        var tooLarge = false;
        long totalLength = 0;

        while (true)
        {
            var result = await _webSocket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return ReceiveOutcome.Closed;
            }

            if (result.MessageType != WebSocketMessageType.Binary)
            {
                _logger.LogWarning("[{SessionId}] Closing connection: received a {Type} WebSocket message.", SessionId, result.MessageType);
                return ReceiveOutcome.NotBinary;
            }

            totalLength += result.Count;
            if (!tooLarge)
            {
                if (totalLength > limit)
                {
                    tooLarge = true;
                    frame.SetLength(0);
                }
                else if (result.Count > 0)
                {
                    frame.Write(buffer, 0, result.Count);
                }
            }

            if (result.EndOfMessage)
            {
                break;
            }
        }

        if (tooLarge)
        {
            _hub.Counters.IncrementOversizeFrames();
            _logger.LogWarning(
                "[{SessionId}] Discarded {Length}-byte frame from VMAC {Vmac}: larger than Max-BVLC-Length {Limit}.",
                SessionId,
                totalLength,
                PeerVmac,
                limit);
            return ReceiveOutcome.TooLarge;
        }

        return ReceiveOutcome.Frame;
    }

    private bool ProcessFrame(byte[] frame)
    {
        Interlocked.Increment(ref _framesReceived);
        Interlocked.Add(ref _bytesReceived, frame.Length);
        Interlocked.Exchange(ref _lastActivityTicks, DateTime.UtcNow.Ticks);
        _hub.Counters.AddReceived(frame.Length);
        _hub.NotifyFrame(ScFrameDirection.Received, this, frame);

        if (_logger.IsEnabled(LogLevel.Trace))
        {
            _logger.LogTrace("[{SessionId}] RX {Length}B: {Hex}", SessionId, frame.Length, ScMessageLogFormatter.FormatHex(frame));
        }

        if (!ScMessage.TryDecode(frame, out var message, out var failure))
        {
            _hub.Counters.IncrementInvalidFrames();
            _logger.LogWarning("[{SessionId}] Invalid BVLC frame from {Vmac}: {Error}", SessionId, PeerVmac, failure.Error);
            if (failure.RequiresNak)
            {
                SendNak((ScMessageFunction)failure.RawFunction, failure.MessageId, failure.ErrorCode, failure.Error, failure.ErrorHeaderMarker);
            }

            if (State == ScPeerConnectionState.AwaitingRequest)
            {
                SetReason(ScDisconnectReason.ProtocolError, failure.Error);
                return false;
            }

            return true;
        }

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug("[{SessionId}] RX {Summary}", SessionId, ScMessageLogFormatter.FormatSummary(message));
        }

        return State switch
        {
            ScPeerConnectionState.AwaitingRequest => HandleAwaitingRequest(message),
            ScPeerConnectionState.Connected => HandleConnected(message),
            _ => false
        };
    }

    private bool HandleAwaitingRequest(ScMessage message)
    {
        if (message.Function != ScMessageFunction.ConnectRequest)
        {
            SetReason(ScDisconnectReason.ProtocolError, $"Expected Connect-Request, received {message.Function}.");
            return false;
        }

        if (message.Originating != null || message.Destination != null)
        {
            Reject(message, ScConstants.ErrorCodeHeaderEncodingError, "Connect-Request must not contain VMAC address fields.",
                ScDisconnectReason.ProtocolError);
            return false;
        }

        if (FindUnderstoodViolation(message) is { } option)
        {
            Reject(message, ScConstants.ErrorCodeHeaderNotUnderstood, "Header option not understood.",
                ScDisconnectReason.ProtocolError, option.GetMarker(false));
            return false;
        }

        if (!ScConnectPayload.TryParse(message.Payload.Span, out var connect))
        {
            var code = message.Payload.IsEmpty ? ScConstants.ErrorCodePayloadExpected : ScConstants.ErrorCodeMessageIncomplete;
            Reject(message, code, "Connect-Request payload is invalid.", ScDisconnectReason.ProtocolError);
            return false;
        }

        var options = _hub.Options;
        if (connect.Vmac == options.HubDeviceVmac)
        {
            Reject(message, ScConstants.ErrorCodeNodeDuplicateVmac, "VMAC is already in use.", ScDisconnectReason.DuplicateVmac,
                vmac: connect.Vmac, uuid: connect.DeviceUuid);
            return false;
        }

        var result = _hub.Registry.TryAdmit(
            this,
            connect.Vmac,
            connect.DeviceUuid,
            Math.Max(1, options.MaxConnections),
            () =>
            {
                PeerVmac = connect.Vmac;
                PeerDeviceUuid = connect.DeviceUuid;
                PeerMaxBvlcLength = connect.MaxBvlcLength;
                PeerMaxNpduLength = connect.MaxNpduLength;
                ConnectedAtUtc = DateTime.UtcNow;
                Volatile.Write(ref _state, (int)ScPeerConnectionState.Connected);
                var accept = ScMessage.CreateConnectAccept(
                    options.HubDeviceVmac,
                    options.HubDeviceUuid,
                    options.MaxBvlcLengthAccepted,
                    options.MaxNpduLengthAccepted,
                    message.MessageId);
                TryEnqueue(accept.ToBytes(), isControl: true);
            },
            out var replaced);

        switch (result)
        {
            case ScAdmitResult.DuplicateVmac:
                Reject(message, ScConstants.ErrorCodeNodeDuplicateVmac, "VMAC is already in use.", ScDisconnectReason.DuplicateVmac,
                    vmac: connect.Vmac, uuid: connect.DeviceUuid);
                return false;

            case ScAdmitResult.ConnectionLimit:
                SendNak(message.Function, message.MessageId, ErrorCodeOther, "Hub connection limit reached.", 0, ErrorClassResources);
                SetReason(ScDisconnectReason.ConnectionLimit, "Hub connection limit reached.");
                _hub.RaiseRejected(this, ScDisconnectReason.ConnectionLimit, "Hub connection limit reached.", connect.Vmac, connect.DeviceUuid);
                MarkHandshakeFinished();
                return false;
        }

        MarkHandshakeFinished();
        _announcedConnected = true;

        if (replaced != null)
        {
            _logger.LogInformation(
                "[{SessionId}] Device UUID {Uuid} reconnected; closing previous session {OldSessionId}.",
                SessionId,
                connect.DeviceUuid,
                replaced.SessionId);
            _ = replaced.TerminateAsync(ScDisconnectReason.Replaced, sendDisconnectRequest: false,
                $"Replaced by session {SessionId}.");
        }

        _logger.LogInformation(
            "[{SessionId}] Node connected: VMAC {Vmac}, UUID {Uuid}, from {RemoteEndPoint}, max BVLC {MaxBvlc}, max NPDU {MaxNpdu}.",
            SessionId,
            connect.Vmac,
            connect.DeviceUuid,
            _info.RemoteEndPoint,
            connect.MaxBvlcLength,
            connect.MaxNpduLength);
        _hub.OnSessionConnected(this);
        return true;
    }

    private bool HandleConnected(ScMessage message)
    {
        switch (message.Function)
        {
            case ScMessageFunction.HeartbeatRequest:
                if (message.Originating != null || message.Destination != null)
                {
                    SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeHeaderEncodingError,
                        "Heartbeat-Request must not contain VMAC address fields.");
                    return true;
                }

                if (FindUnderstoodViolation(message) is { } heartbeatOption)
                {
                    SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeHeaderNotUnderstood,
                        "Header option not understood.", heartbeatOption.GetMarker(false));
                    return true;
                }

                TryEnqueue(ScMessage.CreateConnectionLevel(ScMessageFunction.HeartbeatAck, messageId: message.MessageId).ToBytes(),
                    isControl: true);
                return true;

            case ScMessageFunction.HeartbeatAck:
            case ScMessageFunction.ConnectAccept:
                return true;

            case ScMessageFunction.DisconnectRequest:
                if (FindUnderstoodViolation(message) is { } disconnectOption)
                {
                    SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeHeaderNotUnderstood,
                        "Header option not understood.", disconnectOption.GetMarker(false));
                    return true;
                }

                _logger.LogInformation("[{SessionId}] Disconnect-Request from VMAC {Vmac}.", SessionId, PeerVmac);
                TryEnqueue(ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectAck, messageId: message.MessageId).ToBytes(),
                    isControl: true);
                SetReason(ScDisconnectReason.DisconnectRequested, "Node sent Disconnect-Request.");
                return false;

            case ScMessageFunction.DisconnectAck:
                if (Volatile.Read(ref _terminateRequested) != 0)
                {
                    _disconnectAck.TrySetResult();
                    return true;
                }

                // Unexpected: the peer believes we asked to disconnect. Close, like the reference stack.
                SetReason(ScDisconnectReason.ProtocolError, "Unexpected Disconnect-ACK.");
                return false;

            case ScMessageFunction.ConnectRequest:
                _logger.LogDebug("[{SessionId}] Ignoring Connect-Request on an established connection.", SessionId);
                return true;

            case ScMessageFunction.EncapsulatedNpdu:
            case ScMessageFunction.AddressResolution:
            case ScMessageFunction.AddressResolutionAck:
            case ScMessageFunction.Advertisement:
            case ScMessageFunction.AdvertisementSolicitation:
            case ScMessageFunction.BvlcResult:
            case ScMessageFunction.ProprietaryMessage:
                HandleRelayed(message);
                return true;

            default:
                return true;
        }
    }

    private void HandleRelayed(ScMessage message)
    {
        if (message.Destination == null)
        {
            switch (message.Function)
            {
                case ScMessageFunction.BvlcResult:
                case ScMessageFunction.AddressResolutionAck:
                case ScMessageFunction.Advertisement:
                    // Responses addressed to the hub itself; nothing to do.
                    return;

                case ScMessageFunction.ProprietaryMessage:
                    SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeBvlcProprietaryFunctionUnknown,
                        "Proprietary message not supported by this hub.");
                    return;

                default:
                    SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeHeaderEncodingError,
                        "Destination VMAC is required for messages sent through the hub.");
                    return;
            }
        }

        if (message.Originating != null)
        {
            if (!message.IsBroadcast)
            {
                SendNak(message.Function, message.MessageId, ScConstants.ErrorCodeHeaderEncodingError,
                    "Originating VMAC must be absent in messages sent to the hub.");
            }

            return;
        }

        _hub.Forward(this, message);
    }

    private static ScHeaderOption? FindUnderstoodViolation(ScMessage message)
    {
        // The hub function implements no destination header options, so any option marked
        // must-understand on a message addressed to the hub itself is not understood.
        foreach (var option in message.DestinationOptions)
        {
            if (option.MustUnderstand)
            {
                return option;
            }
        }

        return null;
    }

    private void Reject(
        ScMessage request,
        ushort errorCode,
        string details,
        ScDisconnectReason reason,
        byte errorHeaderMarker = 0,
        ScVmac? vmac = null,
        Guid? uuid = null)
    {
        SendNak(request.Function, request.MessageId, errorCode, details, errorHeaderMarker);
        SetReason(reason, details);
        _logger.LogWarning(
            "[{SessionId}] Rejected Connect-Request from {RemoteEndPoint} (VMAC {Vmac}, UUID {Uuid}): {Details}",
            SessionId,
            _info.RemoteEndPoint,
            vmac,
            uuid,
            details);
        _hub.RaiseRejected(this, reason, details, vmac, uuid);
        MarkHandshakeFinished();
    }

    private void SendNak(
        ScMessageFunction forFunction,
        ushort messageId,
        ushort errorCode,
        string details,
        byte errorHeaderMarker = 0,
        ushort errorClass = ScConstants.ErrorClassCommunication)
    {
        var nak = ScMessage.CreateBvlcResultNak(forFunction, errorClass, errorCode, messageId, details, errorHeaderMarker);
        if (TryEnqueue(nak.ToBytes(), isControl: true))
        {
            _hub.Counters.IncrementNaksSent();
        }

        _logger.LogDebug(
            "[{SessionId}] BVLC-Result NAK for {Function} (msgId 0x{MessageId:X4}): class {ErrorClass}, code {ErrorCode}, {Details}",
            SessionId,
            forFunction,
            messageId,
            errorClass,
            errorCode,
            details);
    }

    private async Task WriterLoopAsync()
    {
        var token = _sessionCts.Token;
        try
        {
            while (await _outbound.Reader.WaitToReadAsync(token).ConfigureAwait(false))
            {
                while (_outbound.Reader.TryRead(out var frame))
                {
                    await _webSocket.SendAsync(frame, WebSocketMessageType.Binary, endOfMessage: true, token).ConfigureAwait(false);
                    Interlocked.Increment(ref _framesSent);
                    Interlocked.Add(ref _bytesSent, frame.Length);
                    _hub.Counters.AddSent(frame.Length);
                    _hub.NotifyFrame(ScFrameDirection.Sent, this, frame);

                    if (_logger.IsEnabled(LogLevel.Trace))
                    {
                        _logger.LogTrace("[{SessionId}] TX {Length}B: {Hex}", SessionId, frame.Length, ScMessageLogFormatter.FormatHex(frame));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Session ending.
        }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or IOException)
        {
            SetReason(ScDisconnectReason.TransportError, ex.Message);
            CancelSession();
        }
    }

    private void MarkHandshakeFinished()
    {
        if (Interlocked.Exchange(ref _handshakeFinished, 1) == 0)
        {
            _hub.OnHandshakeFinished();
        }
    }

    private async Task FinishAsync(Task writerTask)
    {
        Volatile.Write(ref _state, (int)ScPeerConnectionState.Disconnecting);
        _hub.Registry.Remove(this);

        if (Reason == ScDisconnectReason.None)
        {
            SetReason(ScDisconnectReason.ClosedByPeer, null);
        }

        if (Volatile.Read(ref _handshakeFinished) == 0)
        {
            MarkHandshakeFinished();
            _hub.RaiseRejected(this, Reason, _reasonDetails, null, null);
        }

        // Let queued control frames (NAK, Disconnect-ACK) go out before closing.
        _outbound.Writer.TryComplete();
        try
        {
            await writerTask.WaitAsync(CloseHandshakeTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            CancelSession();
        }

        await CloseWebSocketAsync().ConfigureAwait(false);

        if (_announcedConnected)
        {
            _logger.LogInformation(
                "[{SessionId}] Node disconnected: VMAC {Vmac}, UUID {Uuid}, reason {Reason}{Details}.",
                SessionId,
                PeerVmac,
                PeerDeviceUuid,
                Reason,
                string.IsNullOrEmpty(_reasonDetails) ? string.Empty : $" ({_reasonDetails})");
            _hub.OnSessionDisconnected(this, Reason, _reasonDetails);
        }

        Volatile.Write(ref _state, (int)ScPeerConnectionState.Idle);
        _completion.TrySetResult();
    }

    private async Task CloseWebSocketAsync()
    {
        if (_webSocket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(CloseHandshakeTimeout);
            var status = Reason switch
            {
                ScDisconnectReason.ProtocolError => WebSocketCloseStatus.ProtocolError,
                ScDisconnectReason.HubShutdown => WebSocketCloseStatus.EndpointUnavailable,
                ScDisconnectReason.ConnectionLimit => (WebSocketCloseStatus)1013,
                _ => WebSocketCloseStatus.NormalClosure
            };
            await _webSocket.CloseAsync(status, Reason.ToString(), timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            _webSocket.Abort();
        }
    }

    private enum ReceiveOutcome
    {
        Frame,
        Closed,
        NotBinary,
        TooLarge
    }
}
