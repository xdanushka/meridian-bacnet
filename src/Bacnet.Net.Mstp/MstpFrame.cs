using System.Buffers.Binary;

namespace Bacnet.Net.Mstp;

/// <summary>A decoded MS/TP frame. <see cref="Data"/> is the decoded payload (COBS removed).</summary>
public readonly record struct MstpFrame(MstpFrameType FrameType, byte Destination, byte Source, ReadOnlyMemory<byte> Data)
{
    public bool IsBroadcast => Destination == MstpConstants.Broadcast;

    public override string ToString() =>
        $"{FrameType} {Source:X2}->{(IsBroadcast ? "FF (broadcast)" : Destination.ToString("X2"))} {Data.Length}B";
}

public static class MstpFrameCodec
{
    /// <summary>
    /// Encodes a frame with preamble, header, header CRC and (for frames with data) data and data CRC.
    /// For COBS frame types the data is COBS-encoded with a CRC-32K and the length field is
    /// encoded length minus two (Clause 9.10).
    /// </summary>
    public static byte[] Encode(MstpFrameType type, byte destination, byte source, ReadOnlySpan<byte> data)
    {
        byte[] body;
        int lengthField;
        if (MstpFrameTypes.IsCobs(type))
        {
            body = MstpCobs.EncodeFrameData(data);
            lengthField = body.Length - 2;
        }
        else
        {
            if (data.Length > MstpConstants.MaxNpduLength)
            {
                throw new ArgumentException($"Data of {data.Length} octets exceeds {MstpConstants.MaxNpduLength}; use an extended frame type.", nameof(data));
            }

            body = data.ToArray();
            lengthField = body.Length;
        }

        var hasData = body.Length > 0;
        var frame = new byte[2 + MstpConstants.HeaderLength + (hasData ? (MstpFrameTypes.IsCobs(type) ? body.Length : body.Length + 2) : 0)];
        frame[0] = MstpConstants.Preamble1;
        frame[1] = MstpConstants.Preamble2;
        frame[2] = (byte)type;
        frame[3] = destination;
        frame[4] = source;
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(5, 2), (ushort)lengthField);
        frame[7] = MstpCrc.ComputeHeader(frame.AsSpan(2, 5));

        if (!hasData)
        {
            return frame;
        }

        body.CopyTo(frame, 8);
        if (!MstpFrameTypes.IsCobs(type))
        {
            var crc = MstpCrc.ComputeData(body);
            frame[8 + body.Length] = (byte)(crc & 0xFF);
            frame[9 + body.Length] = (byte)(crc >> 8);
        }

        return frame;
    }

    public static byte[] Encode(in MstpFrame frame) => Encode(frame.FrameType, frame.Destination, frame.Source, frame.Data.Span);

    /// <summary>Decodes one complete frame (as produced by <see cref="Encode(MstpFrameType, byte, byte, ReadOnlySpan{byte})"/>); false when invalid.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> bytes, out MstpFrame frame)
    {
        frame = default;
        var receiver = new MstpReceiver();
        MstpFrame? result = null;
        receiver.FrameReceived += f => result = f;
        foreach (var b in bytes)
        {
            receiver.Receive(b, TimeSpan.Zero);
        }

        if (result is { } decoded)
        {
            frame = decoded;
            return true;
        }

        return false;
    }

    /// <summary>Number of octets the frame occupies on the wire.</summary>
    public static int EncodedLength(MstpFrameType type, int dataLength)
    {
        if (dataLength == 0)
        {
            return 2 + MstpConstants.HeaderLength;
        }

        return MstpFrameTypes.IsCobs(type)
            ? 2 + MstpConstants.HeaderLength + MstpCobs.MaxEncodedLength(dataLength) + MstpConstants.CobsEncodedCrcLength
            : 2 + MstpConstants.HeaderLength + dataLength + 2;
    }
}
