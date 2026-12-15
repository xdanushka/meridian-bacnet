using System.Buffers.Binary;

namespace Bacnet.Net.Mstp;

/// <summary>
/// Consistent Overhead Byte Stuffing for extended MS/TP frames (Clause 9.10). Every encoded
/// octet is XORed with 0x55. The encoded frame data is COBS(data) followed by COBS(CRC-32K),
/// where the CRC-32K covers the encoded data octets.
/// </summary>
public static class MstpCobs
{
    /// <summary>Worst-case encoded size of <paramref name="length"/> octets.</summary>
    public static int MaxEncodedLength(int length) => length + (length / 254) + 1;

    public static int Encode(ReadOnlySpan<byte> source, Span<byte> destination, byte mask = MstpConstants.CobsMask)
    {
        var codeIndex = 0;
        var writeIndex = 1;
        byte code = 1;
        byte lastCode = 0;

        foreach (var data in source)
        {
            if (data != 0)
            {
                destination[writeIndex++] = (byte)(data ^ mask);
                code++;
                if (code != 255)
                {
                    continue;
                }
            }

            lastCode = code;
            destination[codeIndex] = (byte)(code ^ mask);
            codeIndex = writeIndex++;
            code = 1;
        }

        // A final block of exactly 254 non-zero octets needs no trailing code octet.
        if (lastCode == 255 && code == 1)
        {
            writeIndex--;
        }
        else
        {
            destination[codeIndex] = (byte)(code ^ mask);
        }

        return writeIndex;
    }

    /// <summary>Decodes COBS data; returns the decoded length or -1 when the encoding is invalid.</summary>
    public static int Decode(ReadOnlySpan<byte> source, Span<byte> destination, byte mask = MstpConstants.CobsMask)
    {
        var readIndex = 0;
        var writeIndex = 0;

        while (readIndex < source.Length)
        {
            var code = (byte)(source[readIndex] ^ mask);
            if (code == 0)
            {
                return -1;
            }

            readIndex++;
            var last = code == 255;
            for (var i = 1; i < code; i++)
            {
                if (readIndex >= source.Length || writeIndex >= destination.Length)
                {
                    return -1;
                }

                var value = (byte)(source[readIndex++] ^ mask);
                if (value == 0)
                {
                    return -1;
                }

                destination[writeIndex++] = value;
            }

            if (!last && readIndex < source.Length)
            {
                if (writeIndex >= destination.Length)
                {
                    return -1;
                }

                destination[writeIndex++] = 0;
            }
        }

        return writeIndex;
    }

    /// <summary>Encodes extended frame data: COBS(data) + COBS(CRC-32K over the encoded data).</summary>
    public static byte[] EncodeFrameData(ReadOnlySpan<byte> data)
    {
        var buffer = new byte[MaxEncodedLength(data.Length) + MstpConstants.CobsEncodedCrcLength + 1];
        var dataLength = Encode(data, buffer);
        var crc = MstpCrc.ComputeCrc32K(buffer.AsSpan(0, dataLength));
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(crcBytes, crc);
        var crcLength = Encode(crcBytes, buffer.AsSpan(dataLength));
        return buffer.AsSpan(0, dataLength + crcLength).ToArray();
    }

    /// <summary>Decodes extended frame data and checks the CRC-32K; null when invalid.</summary>
    public static byte[]? DecodeFrameData(ReadOnlySpan<byte> encoded)
    {
        if (encoded.Length <= MstpConstants.CobsEncodedCrcLength)
        {
            return null;
        }

        var dataPart = encoded[..^MstpConstants.CobsEncodedCrcLength];
        var crcPart = encoded[^MstpConstants.CobsEncodedCrcLength..];

        Span<byte> crcBytes = stackalloc byte[8];
        if (Decode(crcPart, crcBytes) != 4)
        {
            return null;
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(crcBytes) != MstpCrc.ComputeCrc32K(dataPart))
        {
            return null;
        }

        var decoded = new byte[dataPart.Length];
        var length = Decode(dataPart, decoded);
        return length < 0 ? null : decoded.AsSpan(0, length).ToArray();
    }
}
