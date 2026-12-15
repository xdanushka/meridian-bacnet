namespace Bacnet.Net.Mstp;

/// <summary>
/// MS/TP checksums: header CRC-8 (x^8 + x^7 + 1), data CRC-16 (CRC-CCITT, reflected) and
/// CRC-32K (Koopman) for extended frames. Algorithms as in ASHRAE 135 Annex G and Clause 9.10.
/// </summary>
public static class MstpCrc
{
    public const byte HeaderInitial = 0xFF;
    public const ushort DataInitial = 0xFFFF;
    public const uint Crc32KInitial = 0xFFFFFFFF;
    private const uint Crc32KPolynomialReflected = 0xEB31D82E;

    public static byte UpdateHeader(byte data, byte crc)
    {
        int value = crc ^ data;
        value = value ^ (value << 1) ^ (value << 2) ^ (value << 3) ^ (value << 4) ^ (value << 5) ^ (value << 6) ^ (value << 7);
        return (byte)((value & 0xFE) ^ ((value >> 8) & 1));
    }

    public static ushort UpdateData(byte data, ushort crc)
    {
        int low = (crc & 0xFF) ^ data;
        return (ushort)((crc >> 8) ^ (low << 8) ^ (low << 3) ^ (low << 12) ^ (low >> 4) ^ (low & 0x0F) ^ ((low & 0x0F) << 7));
    }

    public static uint UpdateCrc32K(byte data, uint crc)
    {
        for (var bit = 0; bit < 8; bit++)
        {
            if (((data ^ crc) & 1) != 0)
            {
                crc = (crc >> 1) ^ Crc32KPolynomialReflected;
            }
            else
            {
                crc >>= 1;
            }

            data >>= 1;
        }

        return crc;
    }

    /// <summary>Header CRC octet to transmit for the five header octets.</summary>
    public static byte ComputeHeader(ReadOnlySpan<byte> header)
    {
        var crc = HeaderInitial;
        foreach (var b in header)
        {
            crc = UpdateHeader(b, crc);
        }

        return (byte)~crc;
    }

    /// <summary>Data CRC to transmit (low octet first).</summary>
    public static ushort ComputeData(ReadOnlySpan<byte> data)
    {
        var crc = DataInitial;
        foreach (var b in data)
        {
            crc = UpdateData(b, crc);
        }

        return (ushort)~crc;
    }

    /// <summary>CRC-32K to transmit, over the COBS-encoded data octets.</summary>
    public static uint ComputeCrc32K(ReadOnlySpan<byte> data)
    {
        var crc = Crc32KInitial;
        foreach (var b in data)
        {
            crc = UpdateCrc32K(b, crc);
        }

        return ~crc;
    }
}
