namespace Bacnet.Net.Mstp;

/// <summary>
/// Receive side of a serial port: removes the adapter's echo of our own transmissions, feeds
/// octets to the receive state machine and reports activity and frames to the node.
/// Separated from the port so it can be tested without hardware.
/// </summary>
internal sealed class MstpSerialReceivePath
{
    private static readonly TimeSpan EchoWindow = TimeSpan.FromMilliseconds(100);

    private readonly MstpNode _node;
    private readonly MstpReceiver _receiver;
    private readonly List<byte> _held = [];
    private byte[]? _echo;
    private int _echoIndex;
    private TimeSpan _echoDeadline;

    public MstpSerialReceivePath(MstpNode node, TimeSpan frameAbort, bool alwaysExpectEcho)
    {
        _node = node;
        AdapterEchoes = alwaysExpectEcho;
        _receiver = new MstpReceiver(frameAbort);
        _receiver.FrameReceived += frame =>
        {
            FrameReceived?.Invoke(frame);
            _node.ReceiveFrame(frame, LastReceived);
        };
        _receiver.InvalidFrame += error =>
        {
            InvalidFrame?.Invoke(error);
            _node.ReceiveInvalidFrame(LastReceived);
        };
    }

    public event Action<MstpFrame>? FrameReceived;

    public event Action<MstpReceiveError>? InvalidFrame;

    /// <summary>Raised once when the adapter is found to echo our transmissions.</summary>
    public event Action? EchoDetected;

    public bool AdapterEchoes { get; private set; }

    public long EchoedFrames { get; private set; }

    public TimeSpan LastReceived { get; private set; }

    public MstpReceiver Receiver => _receiver;

    public TimeSpan NextDeadline
    {
        get
        {
            var deadline = _receiver.Deadline ?? TimeSpan.MaxValue;
            if (_held.Count > 0 && _echoDeadline < deadline)
            {
                deadline = _echoDeadline;
            }

            return deadline;
        }
    }

    /// <summary>Call after writing a frame: its echo, if the adapter produces one, is expected next.</summary>
    public void Transmitted(byte[] encoded, TimeSpan end, TimeSpan now)
    {
        Release(now);
        _echo = encoded;
        _echoIndex = 0;
        _echoDeadline = end + EchoWindow;
    }

    public void Receive(ReadOnlySpan<byte> octets, TimeSpan time)
    {
        foreach (var b in octets)
        {
            Receive(b, time);
        }
    }

    public void Receive(byte b, TimeSpan time)
    {
        if (_echo != null && time <= _echoDeadline)
        {
            if (b == _echo[_echoIndex])
            {
                _held.Add(b);
                if (++_echoIndex == _echo.Length)
                {
                    _held.Clear();
                    _echo = null;
                    EchoedFrames++;
                    if (!AdapterEchoes)
                    {
                        AdapterEchoes = true;
                        EchoDetected?.Invoke();
                    }
                }

                return;
            }

            // Not our echo: what we held back is real traffic.
            Release(time);
        }

        Feed(b, time);
    }

    /// <summary>Releases held octets when the echo window has passed; checks Tframe_abort.</summary>
    public void Poll(TimeSpan now)
    {
        if (_held.Count > 0 && now > _echoDeadline)
        {
            Release(now);
        }

        _receiver.CheckTimeout(now);
    }

    public void Release(TimeSpan time)
    {
        _echo = null;
        if (_held.Count == 0)
        {
            return;
        }

        var held = _held.ToArray();
        _held.Clear();
        foreach (var b in held)
        {
            Feed(b, time);
        }
    }

    private void Feed(byte b, TimeSpan time)
    {
        LastReceived = time;
        _node.ReceiveOctets(1, time);
        _receiver.Receive(b, time);
    }
}
