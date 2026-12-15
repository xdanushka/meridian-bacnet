using System.Buffers.Binary;

namespace Bacnet.Net.Mstp;

public enum MstpCaptureDirection
{
    Received,
    Sent
}

/// <summary>One frame seen on the line, as transmitted (preamble to data CRC).</summary>
public sealed record MstpCapturedFrame(DateTime TimestampUtc, MstpCaptureDirection Direction, byte[] Bytes, bool Valid)
{
    public MstpFrameType? FrameType => Bytes.Length > 2 ? (MstpFrameType)Bytes[2] : null;
    public byte? Destination => Bytes.Length > 3 ? Bytes[3] : null;
    public byte? Source => Bytes.Length > 4 ? Bytes[4] : null;
}

/// <summary>Receives every frame a port or bus sees, including tokens and polls.</summary>
public interface IMstpFrameObserver
{
    /// <summary>Called on the MS/TP loop thread: must return quickly.</summary>
    void OnFrame(MstpCapturedFrame frame);
}

/// <summary>Ring buffer of captured frames with a fixed capacity.</summary>
public sealed class MstpCaptureBuffer : IMstpFrameObserver
{
    private readonly MstpCapturedFrame[] _ring;
    private readonly object _gate = new();
    private int _next;
    private int _count;
    private long _total;

    public MstpCaptureBuffer(int capacity = 100_000)
    {
        _ring = new MstpCapturedFrame[Math.Max(16, capacity)];
    }

    public bool Enabled { get; set; } = true;

    public long TotalFrames => Interlocked.Read(ref _total);

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void OnFrame(MstpCapturedFrame frame)
    {
        if (!Enabled)
        {
            return;
        }

        lock (_gate)
        {
            _ring[_next] = frame;
            _next = (_next + 1) % _ring.Length;
            _count = Math.Min(_count + 1, _ring.Length);
            _total++;
        }
    }

    public IReadOnlyList<MstpCapturedFrame> Snapshot()
    {
        lock (_gate)
        {
            var result = new MstpCapturedFrame[_count];
            var start = (_next - _count + _ring.Length) % _ring.Length;
            for (var i = 0; i < _count; i++)
            {
                result[i] = _ring[(start + i) % _ring.Length];
            }

            return result;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_ring);
            _next = 0;
            _count = 0;
        }
    }
}

/// <summary>
/// Writes captured frames as a classic pcap file with link type 165 (LINKTYPE_BACNET_MS_TP),
/// which Wireshark decodes as MS/TP with BACnet NPDU and APDU.
/// </summary>
public static class MstpPcapWriter
{
    public const uint LinkTypeBacnetMstp = 165;

    public static void Write(Stream stream, IEnumerable<MstpCapturedFrame> frames)
    {
        Span<byte> header = stackalloc byte[24];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0xA1B2C3D4);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], 2);
        BinaryPrimitives.WriteUInt16LittleEndian(header[6..], 4);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(header[12..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], 65535);
        BinaryPrimitives.WriteUInt32LittleEndian(header[20..], LinkTypeBacnetMstp);
        stream.Write(header);

        Span<byte> record = stackalloc byte[16];
        foreach (var frame in frames)
        {
            var micros = (frame.TimestampUtc - DateTime.UnixEpoch).Ticks / 10;
            BinaryPrimitives.WriteUInt32LittleEndian(record, (uint)(micros / 1_000_000));
            BinaryPrimitives.WriteUInt32LittleEndian(record[4..], (uint)(micros % 1_000_000));
            BinaryPrimitives.WriteUInt32LittleEndian(record[8..], (uint)frame.Bytes.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(record[12..], (uint)frame.Bytes.Length);
            stream.Write(record);
            stream.Write(frame.Bytes);
        }
    }
}
