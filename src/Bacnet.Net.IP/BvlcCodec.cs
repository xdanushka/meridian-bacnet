using System;
using System.Buffers.Binary;

namespace Bacnet.Net.IP;

/// <summary>
/// Static codec for encoding and decoding BACnet Virtual Link Control (BVLC) headers.
/// Operates entirely against Span buffers for zero-allocation performance.
/// </summary>
public static class BvlcCodec
{
    public const byte BvlcTypeBacnetIp = 0x81;
    public const int BvlcHeaderLength = 4;

    /// <summary>
    /// Attempts to parse a BVLC header from the provided buffer.
    /// </summary>
    public static bool TryDecode(ReadOnlySpan<byte> buffer, out BvlcFunction function, out int payloadLength)
    {
        function = default;
        payloadLength = 0;

        if (buffer.Length < BvlcHeaderLength) return false;

        byte bvlcType = buffer[0];
        if (bvlcType != BvlcTypeBacnetIp) return false; // Not a BACnet/IP packet

        function = (BvlcFunction)buffer[1];
        ushort totalLength = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2, 2));

        if (buffer.Length < totalLength) return false; // Incomplete packet, ignore

        payloadLength = totalLength - BvlcHeaderLength;
        return true;
    }

    /// <summary>
    /// Encodes a BVLC header directly into the buffer.
    /// </summary>
    public static bool TryEncode(Span<byte> buffer, BvlcFunction function, int payloadLength)
    {
        if (buffer.Length < BvlcHeaderLength) return false;

        int totalLength = payloadLength + BvlcHeaderLength;
        if (totalLength > ushort.MaxValue) return false;

        buffer[0] = BvlcTypeBacnetIp;
        buffer[1] = (byte)function;
        BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(2, 2), (ushort)totalLength);

        return true;
    }
}
