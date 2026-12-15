using System;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetWeekNDay values.
/// <para>
/// BACnetWeekNDay ::= OCTET STRING (SIZE (3)) 
/// -- month (1..12) 13=odd, 14=even, 255=any
/// -- weekOfMonth (1..5) 6=last, 7=any
/// -- dayOfWeek (1..7) 255=any
/// </para>
/// </summary>
public static class BacnetWeekNDayCodec
{
    /// <summary>
    /// Attempts to decode a BACnetWeekNDay from the current reader position.
    /// Expects 3 octets (usually context-tagged or application-tagged OctetString).
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, uint length, out BacnetWeekNDay weekNDay)
    {
        weekNDay = default;
        if (length != 3) return false;

        if (!reader.TryReadBytes(3, out var b)) return false;

        weekNDay = new BacnetWeekNDay(
            (BacnetMonth)b[0],
            (BacnetWeekOfMonth)b[1],
            (BacnetDayOfWeek)b[2]
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetWeekNDay into the writer buffer as raw bytes.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetWeekNDay weekNDay)
    {
        return writer.TryWriteBytes(new byte[] { (byte)weekNDay.Month, (byte)weekNDay.WeekOfMonth, (byte)weekNDay.DayOfWeek });
    }
}
