using System.Buffers.Binary;

namespace Bacnet.Net.SC;

/// <summary>
/// A BACnet/SC BVLC header option (ASHRAE 135 Annex AB.2.3).
/// </summary>
/// <remarks>
/// Encoding: one marker octet (bit 7 = more options follow, bit 6 = must understand,
/// bit 5 = header data present, bits 4..0 = option type). When header data is present,
/// a 2-octet big-endian length and the data follow the marker.
/// </remarks>
public sealed record ScHeaderOption(byte Type, bool MustUnderstand, ReadOnlyMemory<byte> Data)
{
    /// <summary>Secure Path header option type.</summary>
    public const byte TypeSecurePath = 1;

    /// <summary>Proprietary header option type.</summary>
    public const byte TypeProprietary = 31;

    internal const byte MoreFlag = 0x80;
    internal const byte MustUnderstandFlag = 0x40;
    internal const byte HeaderDataFlag = 0x20;
    internal const byte TypeMask = 0x1F;

    /// <summary>Number of octets this option occupies on the wire.</summary>
    public int EncodedLength => Data.IsEmpty ? 1 : 3 + Data.Length;

    /// <summary>Returns the raw marker octet for this option, as used in BVLC-Result error header markers.</summary>
    public byte GetMarker(bool more)
    {
        var marker = (byte)(Type & TypeMask);
        if (MustUnderstand)
        {
            marker |= MustUnderstandFlag;
        }

        if (!Data.IsEmpty)
        {
            marker |= HeaderDataFlag;
        }

        if (more)
        {
            marker |= MoreFlag;
        }

        return marker;
    }

    internal int WriteTo(Span<byte> destination, bool more)
    {
        destination[0] = GetMarker(more);
        if ((destination[0] & HeaderDataFlag) == 0)
        {
            return 1;
        }

        BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(1, 2), (ushort)Data.Length);
        Data.Span.CopyTo(destination.Slice(3));
        return 3 + Data.Length;
    }

    /// <summary>
    /// Parses a header option list starting at <paramref name="offset"/>.
    /// </summary>
    internal static bool TryParseList(
        ReadOnlySpan<byte> buffer,
        ref int offset,
        out List<ScHeaderOption> options,
        out byte failedMarker,
        out string? error)
    {
        options = [];
        failedMarker = 0;
        error = null;

        while (true)
        {
            if (offset >= buffer.Length)
            {
                error = "Header option list is truncated.";
                return false;
            }

            var marker = buffer[offset];
            failedMarker = marker;
            offset++;

            ReadOnlyMemory<byte> data = ReadOnlyMemory<byte>.Empty;
            if ((marker & HeaderDataFlag) != 0)
            {
                if (offset + 2 > buffer.Length)
                {
                    error = "Header option length is truncated.";
                    return false;
                }

                var length = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(offset, 2));
                offset += 2;
                if (offset + length > buffer.Length)
                {
                    error = "Header option data is truncated.";
                    return false;
                }

                data = buffer.Slice(offset, length).ToArray();
                offset += length;
            }

            var type = (byte)(marker & TypeMask);
            if (type == TypeSecurePath && !data.IsEmpty)
            {
                error = "Secure Path header option must not carry data.";
                return false;
            }

            if (type == TypeProprietary && data.Length < 3)
            {
                error = "Proprietary header option requires vendor identifier and type.";
                return false;
            }

            options.Add(new ScHeaderOption(type, (marker & MustUnderstandFlag) != 0, data));

            if ((marker & MoreFlag) == 0)
            {
                failedMarker = 0;
                return true;
            }
        }
    }
}
