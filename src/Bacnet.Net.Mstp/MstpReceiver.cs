using System.Buffers.Binary;

namespace Bacnet.Net.Mstp;

public enum MstpReceiveError
{
    HeaderCrc,
    DataCrc,
    FrameTooLong,
    Timeout,
    InvalidCobs
}

/// <summary>
/// Receive Frame state machine (Clause 9.5.4): turns a stream of octets into frames.
/// Resynchronises on the preamble and abandons a frame when the gap between octets
/// exceeds Tframe_abort. Not thread-safe; call from one thread.
/// </summary>
public sealed class MstpReceiver
{
    private enum State
    {
        Idle,
        Preamble,
        Header,
        Data,
        SkipData
    }

    private readonly byte[] _header = new byte[MstpConstants.HeaderLength];
    private readonly byte[] _data = new byte[MstpConstants.MaxFrameDataLength + 2];
    private readonly int _maxDataLength;
    private State _state = State.Idle;
    private int _index;
    private int _dataLength;
    private TimeSpan _lastOctet;

    public MstpReceiver(TimeSpan? frameAbort = null, int maxDataLength = MstpConstants.MaxFrameDataLength)
    {
        FrameAbort = frameAbort ?? TimeSpan.FromMilliseconds(100);
        _maxDataLength = Math.Min(maxDataLength, MstpConstants.MaxFrameDataLength);
    }

    /// <summary>Maximum gap between two octets of one frame.</summary>
    public TimeSpan FrameAbort { get; set; }

    /// <summary>Raised for every frame with valid CRCs, whatever its destination.</summary>
    public event Action<MstpFrame>? FrameReceived;

    /// <summary>Raised when a frame is abandoned or has a bad CRC (an "invalid frame" event for the node).</summary>
    public event Action<MstpReceiveError>? InvalidFrame;

    public bool InFrame => _state is not State.Idle;

    public long HeaderCrcErrors { get; private set; }
    public long DataCrcErrors { get; private set; }
    public long Timeouts { get; private set; }
    public long FramesTooLong { get; private set; }

    /// <summary>Time after which <see cref="CheckTimeout"/> abandons the frame in progress, or null.</summary>
    public TimeSpan? Deadline => InFrame ? _lastOctet + FrameAbort : null;

    public void Receive(ReadOnlySpan<byte> octets, TimeSpan now)
    {
        foreach (var b in octets)
        {
            Receive(b, now);
        }
    }

    public void Receive(byte b, TimeSpan now)
    {
        if (InFrame && now - _lastOctet > FrameAbort)
        {
            Abort(MstpReceiveError.Timeout);
        }

        _lastOctet = now;

        switch (_state)
        {
            case State.Idle:
                if (b == MstpConstants.Preamble1)
                {
                    _state = State.Preamble;
                }

                break;

            case State.Preamble:
                if (b == MstpConstants.Preamble2)
                {
                    _state = State.Header;
                    _index = 0;
                }
                else if (b != MstpConstants.Preamble1)
                {
                    _state = State.Idle;
                }

                break;

            case State.Header:
                _header[_index++] = b;
                if (_index < MstpConstants.HeaderLength)
                {
                    break;
                }

                var crc = MstpCrc.HeaderInitial;
                foreach (var h in _header)
                {
                    crc = MstpCrc.UpdateHeader(h, crc);
                }

                if (crc != MstpConstants.HeaderCrcResidue)
                {
                    HeaderCrcErrors++;
                    Abort(MstpReceiveError.HeaderCrc);
                    break;
                }

                _dataLength = BinaryPrimitives.ReadUInt16BigEndian(_header.AsSpan(3, 2));
                _index = 0;
                if (_dataLength == 0)
                {
                    _state = State.Idle;
                    FrameReceived?.Invoke(new MstpFrame((MstpFrameType)_header[0], _header[1], _header[2], ReadOnlyMemory<byte>.Empty));
                }
                else if (_dataLength > _maxDataLength)
                {
                    _state = State.SkipData;
                }
                else
                {
                    _state = State.Data;
                }

                break;

            case State.Data:
                _data[_index++] = b;
                if (_index == _dataLength + 2)
                {
                    _state = State.Idle;
                    CompleteDataFrame();
                }

                break;

            case State.SkipData:
                if (++_index == _dataLength + 2)
                {
                    _state = State.Idle;
                    FramesTooLong++;
                    InvalidFrame?.Invoke(MstpReceiveError.FrameTooLong);
                }

                break;
        }
    }

    /// <summary>Abandons a frame whose next octet did not arrive within Tframe_abort.</summary>
    public void CheckTimeout(TimeSpan now)
    {
        if (InFrame && now - _lastOctet > FrameAbort)
        {
            Abort(MstpReceiveError.Timeout);
        }
    }

    public void Reset() => _state = State.Idle;

    private void CompleteDataFrame()
    {
        var type = (MstpFrameType)_header[0];
        var total = _dataLength + 2;

        if (MstpFrameTypes.IsCobs(type))
        {
            var decoded = MstpCobs.DecodeFrameData(_data.AsSpan(0, total));
            if (decoded == null)
            {
                DataCrcErrors++;
                InvalidFrame?.Invoke(MstpReceiveError.InvalidCobs);
                return;
            }

            FrameReceived?.Invoke(new MstpFrame(type, _header[1], _header[2], decoded));
            return;
        }

        var crc = MstpCrc.DataInitial;
        for (var i = 0; i < total; i++)
        {
            crc = MstpCrc.UpdateData(_data[i], crc);
        }

        if (crc != MstpConstants.DataCrcResidue)
        {
            DataCrcErrors++;
            InvalidFrame?.Invoke(MstpReceiveError.DataCrc);
            return;
        }

        FrameReceived?.Invoke(new MstpFrame(type, _header[1], _header[2], _data.AsSpan(0, _dataLength).ToArray()));
    }

    private void Abort(MstpReceiveError error)
    {
        var wasInFrame = _state is State.Header or State.Data or State.SkipData;
        _state = State.Idle;
        if (error == MstpReceiveError.Timeout)
        {
            if (!wasInFrame)
            {
                // Only a lone preamble octet: not a frame.
                return;
            }

            Timeouts++;
        }

        InvalidFrame?.Invoke(error);
    }
}
