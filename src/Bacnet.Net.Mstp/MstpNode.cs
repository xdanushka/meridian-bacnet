using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.Mstp;

public enum MstpMasterState
{
    Initialize,
    Idle,
    UseToken,
    WaitForReply,
    DoneWithToken,
    PassToken,
    NoToken,
    PollForMaster,
    AnswerDataRequest
}

/// <summary>Sends an encoded frame on the medium.</summary>
public interface IMstpTransmitter
{
    /// <summary>Starts transmitting; returns the time the last octet leaves the line.</summary>
    TimeSpan Transmit(byte[] encoded, in MstpFrame frame, TimeSpan now);
}

/// <summary>Counters and state of one node.</summary>
public sealed record MstpNodeStatus
{
    public byte MacAddress { get; init; }
    public MstpRole Role { get; init; }
    public MstpMasterState State { get; init; }
    public byte NextStation { get; init; }
    public bool SoleMaster { get; init; }
    public bool HasToken { get; init; }
    public DateTime? LastTokenUtc { get; init; }
    public long TokensReceived { get; init; }
    public long FramesSent { get; init; }
    public long FramesReceived { get; init; }
    public long DataFramesSent { get; init; }
    public long DataFramesReceived { get; init; }
    public long InvalidFrames { get; init; }
    public long LostTokens { get; init; }
    public long TokensGenerated { get; init; }
    public long RepliesPostponed { get; init; }
    public long ReplyTimeouts { get; init; }
    public long Dropped { get; init; }
    public int QueueLength { get; init; }
    public IReadOnlyList<byte> KnownMasters { get; init; } = [];
    public IReadOnlyList<byte> KnownSlaves { get; init; } = [];
}

/// <summary>
/// Master and slave node state machines (Clause 9.5.6 and 9.5.7). Event-driven and single
/// threaded: the host calls <see cref="Start"/>, <see cref="ReceiveOctets"/>,
/// <see cref="ReceiveFrame"/>, <see cref="ReceiveInvalidFrame"/> and <see cref="Run"/> from one
/// thread, and calls <see cref="Run"/> again at <see cref="NextDeadline"/>.
/// <see cref="Enqueue"/> may be called from any thread.
/// </summary>
public sealed class MstpNode
{
    private const int MaxTransitionsPerRun = 1000;

    private readonly MstpOptions _options;
    private readonly IMstpTransmitter _transmitter;
    private readonly ILogger _logger;
    private readonly LinkedList<Outgoing> _queue = new();
    private readonly object _queueLock = new();
    private readonly SortedSet<byte> _masters = [];
    private readonly SortedSet<byte> _slaves = [];
    private readonly object _stationLock = new();

    // Clause 9.5.2 variables
    private MstpMasterState _state = MstpMasterState.Initialize;
    private byte _ts;
    private byte _ns;
    private byte _ps;
    private int _tokenCount;
    private int _frameCount;
    private int _retryCount;
    private bool _soleMaster;
    private int _eventCount;
    private TimeSpan _lastActivity;
    private bool _receivedValidFrame;
    private bool _receivedInvalidFrame;
    private MstpFrame _frame;
    private MstpFrame _request;
    private TimeSpan _requestTime;
    private bool _started;

    private long _tokensReceived;
    private long _framesSent;
    private long _framesReceived;
    private long _dataSent;
    private long _dataReceived;
    private long _invalid;
    private long _lostTokens;
    private long _tokensGenerated;
    private long _postponed;
    private long _replyTimeouts;
    private long _dropped;
    private DateTime? _lastTokenUtc;

    public MstpNode(MstpOptions options, IMstpTransmitter transmitter, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(options));
        }

        _options = options.Clone();
        _transmitter = transmitter ?? throw new ArgumentNullException(nameof(transmitter));
        _logger = logger ?? NullLogger.Instance;
        _ts = _options.MacAddress;
    }

    public MstpOptions Options => _options;
    public byte MacAddress => _ts;
    public MstpRole Role => _options.Role;
    public MstpMasterState State => _state;

    /// <summary>Data frame addressed to this node or broadcast. Raised on the host thread; do not block.</summary>
    public event Action<MstpFrame>? DataReceived;

    /// <summary>Set by the host: wakes its loop after <see cref="Enqueue"/>.</summary>
    public Action? WorkSignal { get; set; }

    /// <summary>Time the host must call <see cref="Run"/> next, or <see cref="TimeSpan.MaxValue"/>.</summary>
    public TimeSpan NextDeadline
    {
        get
        {
            if (!_started)
            {
                return TimeSpan.MaxValue;
            }

            if (_options.Role == MstpRole.Slave)
            {
                return _state == MstpMasterState.AnswerDataRequest ? _requestTime + _options.ReplyDelay : TimeSpan.MaxValue;
            }

            return _state switch
            {
                MstpMasterState.Idle => _lastActivity + _options.NoTokenTimeout,
                MstpMasterState.WaitForReply => _lastActivity + _options.ReplyTimeout,
                MstpMasterState.PassToken or MstpMasterState.PollForMaster => _lastActivity + _options.UsageTimeout + TimeSpan.FromTicks(1),
                MstpMasterState.NoToken => _lastActivity + _options.NoTokenTimeout + _options.SlotTime * _ts,
                MstpMasterState.AnswerDataRequest => _requestTime + _options.ReplyDelay + TimeSpan.FromTicks(1),
                _ => TimeSpan.Zero
            };
        }
    }

    /// <summary>
    /// Queues an NPDU for transmission. Returns false when the queue is full or the NPDU is too
    /// long. Broadcasts are always sent as Data Not Expecting Reply.
    /// </summary>
    public bool Enqueue(byte destination, ReadOnlyMemory<byte> npdu, bool expectingReply, TimeSpan now)
    {
        if (npdu.Length > _options.MaxNpduLength)
        {
            Interlocked.Increment(ref _dropped);
            return false;
        }

        lock (_queueLock)
        {
            if (_queue.Count >= _options.MaxQueueLength)
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }

            _queue.AddLast(new Outgoing(destination, npdu.ToArray(), expectingReply && destination != MstpConstants.Broadcast, now));
        }

        WorkSignal?.Invoke();
        return true;
    }

    public int QueueLength
    {
        get
        {
            lock (_queueLock)
            {
                return _queue.Count;
            }
        }
    }

    public void Start(TimeSpan now)
    {
        // INITIALIZE (Clause 9.5.6.1)
        _ns = _ts;
        _ps = _ts;
        _tokenCount = MstpConstants.Npoll;
        _soleMaster = false;
        _receivedValidFrame = false;
        _receivedInvalidFrame = false;
        _eventCount = 0;
        _lastActivity = now;
        _state = MstpMasterState.Idle;
        _started = true;
    }

    public void Stop() => _started = false;

    /// <summary>Octets seen on the line (other stations' transmissions): resets the silence timer.</summary>
    public void ReceiveOctets(int count, TimeSpan now)
    {
        _eventCount += count;
        _lastActivity = now;
    }

    public void ReceiveFrame(in MstpFrame frame, TimeSpan now)
    {
        _lastActivity = now;
        _framesReceived++;
        TrackStation(frame);
        if (frame.Source == _ts && frame.FrameType != MstpFrameType.Token)
        {
            // Our own address from another station: duplicate MAC on the segment.
            _logger.LogWarning("MS/TP: received {Frame} with this station's own address {Mac} as source; duplicate MAC on the segment?", frame, _ts);
        }

        _frame = frame;
        _receivedValidFrame = true;
        Run(now);
    }

    public void ReceiveInvalidFrame(TimeSpan now)
    {
        _lastActivity = now;
        _invalid++;
        _receivedInvalidFrame = true;
        Run(now);
    }

    public MstpNodeStatus GetStatus()
    {
        byte[] masters;
        byte[] slaves;
        lock (_stationLock)
        {
            masters = [.. _masters];
            slaves = [.. _slaves];
        }

        return new MstpNodeStatus
        {
            MacAddress = _ts,
            Role = _options.Role,
            State = _state,
            NextStation = _ns,
            SoleMaster = _soleMaster,
            HasToken = _state is MstpMasterState.UseToken or MstpMasterState.WaitForReply or MstpMasterState.DoneWithToken,
            LastTokenUtc = _lastTokenUtc,
            TokensReceived = Interlocked.Read(ref _tokensReceived),
            FramesSent = Interlocked.Read(ref _framesSent),
            FramesReceived = Interlocked.Read(ref _framesReceived),
            DataFramesSent = Interlocked.Read(ref _dataSent),
            DataFramesReceived = Interlocked.Read(ref _dataReceived),
            InvalidFrames = Interlocked.Read(ref _invalid),
            LostTokens = Interlocked.Read(ref _lostTokens),
            TokensGenerated = Interlocked.Read(ref _tokensGenerated),
            RepliesPostponed = Interlocked.Read(ref _postponed),
            ReplyTimeouts = Interlocked.Read(ref _replyTimeouts),
            Dropped = Interlocked.Read(ref _dropped),
            QueueLength = QueueLength,
            KnownMasters = masters,
            KnownSlaves = slaves
        };
    }

    /// <summary>Runs the state machine until it waits for an event or a timeout.</summary>
    public void Run(TimeSpan now)
    {
        if (!_started)
        {
            return;
        }

        for (var i = 0; i < MaxTransitionsPerRun; i++)
        {
            var again = _options.Role == MstpRole.Slave ? RunSlave(now) : RunMaster(now);
            if (!again)
            {
                return;
            }
        }
    }

    private TimeSpan Silence(TimeSpan now) => now - _lastActivity;

    private byte NextAddress(byte address) => (byte)((address + 1) % (_options.MaxMaster + 1));

    // ----------------------------------------------------------------- master (9.5.6)

    private bool RunMaster(TimeSpan now)
    {
        switch (_state)
        {
            case MstpMasterState.Idle:
                return MasterIdle(now);

            case MstpMasterState.UseToken:
                return UseToken(now);

            case MstpMasterState.WaitForReply:
                return WaitForReply(now);

            case MstpMasterState.DoneWithToken:
                return DoneWithToken(now);

            case MstpMasterState.PassToken:
                return PassToken(now);

            case MstpMasterState.NoToken:
                return NoToken(now);

            case MstpMasterState.PollForMaster:
                return PollForMaster(now);

            case MstpMasterState.AnswerDataRequest:
                return AnswerDataRequest(now, master: true);

            default:
                _state = MstpMasterState.Idle;
                return true;
        }
    }

    private bool MasterIdle(TimeSpan now)
    {
        if (_receivedInvalidFrame)
        {
            _receivedInvalidFrame = false;
            return false;
        }

        if (_receivedValidFrame)
        {
            _receivedValidFrame = false;
            var frame = _frame;
            var forUs = frame.Destination == _ts;
            if (!forUs && !frame.IsBroadcast)
            {
                return false; // ReceivedUnwantedFrame
            }

            switch (frame.FrameType)
            {
                case MstpFrameType.Token when forUs:
                    _tokensReceived++;
                    _lastTokenUtc = DateTime.UtcNow;
                    _frameCount = 0;
                    _soleMaster = false;
                    _state = MstpMasterState.UseToken;
                    return true;

                case MstpFrameType.PollForMaster when forUs:
                    Send(MstpFrameType.ReplyToPollForMaster, frame.Source, default, now);
                    return false;

                case MstpFrameType.TestRequest when forUs:
                    Send(MstpFrameType.TestResponse, frame.Source, frame.Data, now);
                    return false;

                case MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetExtendedDataExpectingReply when forUs:
                    Deliver(frame);
                    _request = frame;
                    _requestTime = now;
                    _state = MstpMasterState.AnswerDataRequest;
                    return true;

                case MstpFrameType.BacnetDataNotExpectingReply or MstpFrameType.BacnetExtendedDataNotExpectingReply:
                case MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetExtendedDataExpectingReply: // broadcast
                    Deliver(frame);
                    return false;

                default:
                    return false;
            }
        }

        if (Silence(now) >= _options.NoTokenTimeout)
        {
            // LostToken
            _lostTokens++;
            _eventCount = 0;
            _state = MstpMasterState.NoToken;
            return true;
        }

        return false;
    }

    private bool UseToken(TimeSpan now)
    {
        var next = Dequeue(now);
        if (next == null)
        {
            // NothingToSend
            _frameCount = _options.MaxInfoFrames;
            _state = MstpMasterState.DoneWithToken;
            return true;
        }

        var type = DataFrameType(next.Npdu.Length, next.ExpectingReply);
        Send(type, next.Destination, next.Npdu, now);
        _dataSent++;
        _frameCount++;
        _state = next.ExpectingReply ? MstpMasterState.WaitForReply : MstpMasterState.DoneWithToken;
        return _state == MstpMasterState.DoneWithToken;
    }

    private bool WaitForReply(TimeSpan now)
    {
        if (_receivedValidFrame)
        {
            _receivedValidFrame = false;
            var frame = _frame;
            if (frame.Destination == _ts)
            {
                switch (frame.FrameType)
                {
                    case MstpFrameType.BacnetDataNotExpectingReply or MstpFrameType.BacnetExtendedDataNotExpectingReply or MstpFrameType.TestResponse:
                        // ReceivedReply
                        if (frame.FrameType != MstpFrameType.TestResponse)
                        {
                            Deliver(frame);
                        }

                        _state = MstpMasterState.DoneWithToken;
                        return true;

                    case MstpFrameType.ReplyPostponed:
                        _state = MstpMasterState.DoneWithToken;
                        return true;
                }
            }

            // ReceivedUnexpectedFrame: lost synchronisation; process it in IDLE.
            _receivedValidFrame = true;
            _state = MstpMasterState.Idle;
            return true;
        }

        if (_receivedInvalidFrame)
        {
            _receivedInvalidFrame = false;
            _state = MstpMasterState.DoneWithToken;
            return true;
        }

        if (Silence(now) >= _options.ReplyTimeout)
        {
            _replyTimeouts++;
            _frameCount = _options.MaxInfoFrames;
            _state = MstpMasterState.DoneWithToken;
            return true;
        }

        return false;
    }

    private bool DoneWithToken(TimeSpan now)
    {
        var nextThisStation = NextAddress(_ts);
        var nextNextStation = NextAddress(_ns);
        var nextPollStation = NextAddress(_ps);

        if (_frameCount < _options.MaxInfoFrames)
        {
            // SendAnotherFrame
            _state = MstpMasterState.UseToken;
            return true;
        }

        if (!_soleMaster && _ns == _ts)
        {
            // NextStationUnknown
            _ps = nextThisStation;
            Send(MstpFrameType.PollForMaster, _ps, default, now);
            _retryCount = 0;
            _state = MstpMasterState.PollForMaster;
            return false;
        }

        if (_tokenCount < MstpConstants.Npoll - 1)
        {
            if (_soleMaster && _ns != nextThisStation)
            {
                // SoleMaster: keep the token.
                _frameCount = 0;
                _tokenCount++;
                _state = MstpMasterState.UseToken;
                return true;
            }

            // SendToken
            _tokenCount++;
            Send(MstpFrameType.Token, _ns, default, now);
            _retryCount = 0;
            _eventCount = 0;
            _state = MstpMasterState.PassToken;
            return false;
        }

        if (nextPollStation == _ns)
        {
            if (_soleMaster)
            {
                // SoleMasterRestartMaintenancePFM
                _ps = nextNextStation;
                Send(MstpFrameType.PollForMaster, _ps, default, now);
                _ns = _ts;
                _retryCount = 0;
                _tokenCount = 1;
                _state = MstpMasterState.PollForMaster;
                return false;
            }

            // ResetMaintenancePFM
            _ps = _ts;
            Send(MstpFrameType.Token, _ns, default, now);
            _retryCount = 0;
            _tokenCount = 1;
            _eventCount = 0;
            _state = MstpMasterState.PassToken;
            return false;
        }

        // SendMaintenancePFM
        _ps = nextPollStation;
        Send(MstpFrameType.PollForMaster, _ps, default, now);
        _retryCount = 0;
        _state = MstpMasterState.PollForMaster;
        return false;
    }

    private bool PassToken(TimeSpan now)
    {
        if (Silence(now) <= _options.UsageTimeout)
        {
            if (_eventCount > MstpConstants.NminOctets)
            {
                // SawTokenUser
                _state = MstpMasterState.Idle;
                return true;
            }

            return false;
        }

        if (_retryCount < MstpConstants.NretryToken)
        {
            // RetrySendToken
            _retryCount++;
            Send(MstpFrameType.Token, _ns, default, now);
            _eventCount = 0;
            return false;
        }

        // FindNewSuccessor
        _ps = NextAddress(_ns);
        Send(MstpFrameType.PollForMaster, _ps, default, now);
        _ns = _ts;
        _retryCount = 0;
        _tokenCount = 0;
        _state = MstpMasterState.PollForMaster;
        return false;
    }

    private bool NoToken(TimeSpan now)
    {
        var mySlot = _options.NoTokenTimeout + _options.SlotTime * _ts;
        if (Silence(now) < mySlot)
        {
            if (_eventCount > MstpConstants.NminOctets)
            {
                // SawFrame: a station at a lower address is generating the token.
                _state = MstpMasterState.Idle;
                return true;
            }

            return false;
        }

        if (_eventCount > MstpConstants.NminOctets)
        {
            _state = MstpMasterState.Idle;
            return true;
        }

        // GenerateToken (also when the slot was missed because of scheduling delay)
        _tokensGenerated++;
        _ps = NextAddress(_ts);
        Send(MstpFrameType.PollForMaster, _ps, default, now);
        _ns = _ts;
        _retryCount = 0;
        _tokenCount = 0;
        _state = MstpMasterState.PollForMaster;
        return false;
    }

    private bool PollForMaster(TimeSpan now)
    {
        if (_receivedValidFrame)
        {
            _receivedValidFrame = false;
            var frame = _frame;
            if (frame.Destination == _ts && frame.FrameType == MstpFrameType.ReplyToPollForMaster)
            {
                // ReceivedReplyToPFM
                _soleMaster = false;
                _ns = frame.Source;
                _eventCount = 0;
                Send(MstpFrameType.Token, _ns, default, now);
                _ps = _ts;
                _tokenCount = 0;
                _retryCount = 0;
                _state = MstpMasterState.PassToken;
                return false;
            }

            // ReceivedUnexpectedFrame: drop the token and resynchronise.
            _receivedValidFrame = true;
            _state = MstpMasterState.Idle;
            return true;
        }

        if (Silence(now) > _options.UsageTimeout || _receivedInvalidFrame)
        {
            _receivedInvalidFrame = false;
            if (_soleMaster)
            {
                _frameCount = 0;
                _state = MstpMasterState.UseToken;
                return true;
            }

            if (_ns != _ts)
            {
                // DoneWithPFM
                _eventCount = 0;
                Send(MstpFrameType.Token, _ns, default, now);
                _retryCount = 0;
                _state = MstpMasterState.PassToken;
                return false;
            }

            var nextPollStation = NextAddress(_ps);
            if (nextPollStation != _ts)
            {
                // SendNextPFM
                _ps = nextPollStation;
                Send(MstpFrameType.PollForMaster, _ps, default, now);
                _retryCount = 0;
                return false;
            }

            // DeclareSoleMaster
            _soleMaster = true;
            _frameCount = 0;
            _state = MstpMasterState.UseToken;
            return true;
        }

        return false;
    }

    // --------------------------------------------------- answer (9.5.6.10 / 9.5.7.2)

    private bool AnswerDataRequest(TimeSpan now, bool master)
    {
        var reply = TakeReply(_request);
        if (reply != null)
        {
            Send(DataFrameType(reply.Npdu.Length, expectingReply: false), _request.Source, reply.Npdu, now);
            _dataSent++;
            _state = MstpMasterState.Idle;
            return false;
        }

        if (now - _requestTime > _options.ReplyDelay)
        {
            if (master)
            {
                // DeferredReply: the reply goes out when this node holds the token.
                _postponed++;
                Send(MstpFrameType.ReplyPostponed, _request.Source, default, now);
            }

            _state = MstpMasterState.Idle;
            return false;
        }

        return false;
    }

    // ----------------------------------------------------------------- slave (9.5.7)

    private bool RunSlave(TimeSpan now)
    {
        if (_state == MstpMasterState.AnswerDataRequest)
        {
            var result = AnswerDataRequest(now, master: false);
            if (_state == MstpMasterState.Idle)
            {
                DropUnsolicited();
            }

            return result;
        }

        _state = MstpMasterState.Idle;
        _receivedInvalidFrame = false;
        DropUnsolicited();

        if (!_receivedValidFrame)
        {
            return false;
        }

        _receivedValidFrame = false;
        var frame = _frame;
        var forUs = frame.Destination == _ts;
        switch (frame.FrameType)
        {
            case MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetExtendedDataExpectingReply when forUs:
                Deliver(frame);
                _request = frame;
                _requestTime = now;
                _state = MstpMasterState.AnswerDataRequest;
                return true;

            case MstpFrameType.TestRequest when forUs:
                Send(MstpFrameType.TestResponse, frame.Source, frame.Data, now);
                return false;

            case MstpFrameType.BacnetDataNotExpectingReply or MstpFrameType.BacnetExtendedDataNotExpectingReply when forUs || frame.IsBroadcast:
            case MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetExtendedDataExpectingReply when frame.IsBroadcast:
                Deliver(frame);
                return false;

            default:
                return false;
        }
    }

    /// <summary>A slave cannot initiate: frames that are not the reply to a request are discarded.</summary>
    private void DropUnsolicited()
    {
        lock (_queueLock)
        {
            if (_queue.Count == 0)
            {
                return;
            }

            _dropped += _queue.Count;
            _queue.Clear();
        }
    }

    // ----------------------------------------------------------------- helpers

    private MstpFrameType DataFrameType(int length, bool expectingReply)
    {
        var extended = length > MstpConstants.MaxNpduLength;
        return (extended, expectingReply) switch
        {
            (true, true) => MstpFrameType.BacnetExtendedDataExpectingReply,
            (true, false) => MstpFrameType.BacnetExtendedDataNotExpectingReply,
            (false, true) => MstpFrameType.BacnetDataExpectingReply,
            _ => MstpFrameType.BacnetDataNotExpectingReply
        };
    }

    private void Send(MstpFrameType type, byte destination, ReadOnlyMemory<byte> data, TimeSpan now)
    {
        var frame = new MstpFrame(type, destination, _ts, data);
        var encoded = MstpFrameCodec.Encode(type, destination, _ts, data.Span);
        _lastActivity = _transmitter.Transmit(encoded, frame, now);
        _framesSent++;
    }

    private void Deliver(in MstpFrame frame)
    {
        _dataReceived++;
        try
        {
            DataReceived?.Invoke(frame);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MS/TP data handler failed.");
        }
    }

    private void TrackStation(in MstpFrame frame)
    {
        lock (_stationLock)
        {
            switch (frame.FrameType)
            {
                case MstpFrameType.Token or MstpFrameType.PollForMaster or MstpFrameType.ReplyToPollForMaster:
                    _masters.Add(frame.Source);
                    _slaves.Remove(frame.Source);
                    break;

                case MstpFrameType.BacnetDataNotExpectingReply or MstpFrameType.BacnetExtendedDataNotExpectingReply or MstpFrameType.TestResponse
                    when !_masters.Contains(frame.Source):
                    // Answers from a station that never holds the token: a slave.
                    _slaves.Add(frame.Source);
                    break;
            }
        }
    }

    private Outgoing? Dequeue(TimeSpan now)
    {
        lock (_queueLock)
        {
            while (_queue.First is { } first)
            {
                _queue.RemoveFirst();
                if (now - first.Value.EnqueuedAt <= _options.MaxQueueAge)
                {
                    return first.Value;
                }

                _dropped++;
            }

            return null;
        }
    }

    private Outgoing? TakeReply(in MstpFrame request)
    {
        lock (_queueLock)
        {
            for (var node = _queue.First; node != null; node = node.Next)
            {
                var candidate = node.Value;
                if (candidate.Destination == request.Source &&
                    !candidate.ExpectingReply &&
                    MstpReplyMatcher.IsReply(request.Data.Span, candidate.Npdu))
                {
                    _queue.Remove(node);
                    return candidate;
                }
            }

            return null;
        }
    }

    private sealed record Outgoing(byte Destination, byte[] Npdu, bool ExpectingReply, TimeSpan EnqueuedAt);
}
