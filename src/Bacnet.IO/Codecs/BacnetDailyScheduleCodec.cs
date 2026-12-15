using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetDailySchedule SEQUENCE values.
/// <para>
/// BACnetDailySchedule ::= SEQUENCE { 
///     day-schedule [0] SEQUENCE OF BACnetTimeValue 
/// }
/// </para>
/// </summary>
public static class BacnetDailyScheduleCodec
{
    /// <summary>
    /// Attempts to decode a BACnetDailySchedule from the current reader position.
    /// Expects an opening tag [0], then a sequence of application-tagged TimeValues until closing tag [0].
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetDailySchedule dailySchedule)
    {
        dailySchedule = default;
        var backup = reader;

        // 1. [0] Opening Tag
        if (!reader.TryReadOpeningTag(0)) return false;

        var entries = new List<BacnetTimeValue>();
        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var tag)) break;
            if (tag.IsClosingTagOf(0)) break;

            if (BacnetTimeValueCodec.TryDecode(ref reader, out var tv))
            {
                entries.Add(tv);
            }
            else
            {
                // If we can't decode a TimeValue, the entire sequence is invalid
                reader = backup;
                return false;
            }
        }

        // 2. [0] Closing Tag
        if (!reader.TryReadClosingTag(0))
        {
            reader = backup;
            return false;
        }

        dailySchedule = new BacnetDailySchedule(entries);
        return true;
    }

    /// <summary>
    /// Encodes a BACnetDailySchedule into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetDailySchedule dailySchedule)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var entry in dailySchedule.DaySchedule)
        {
            if (!BacnetTimeValueCodec.TryEncode(ref writer, entry)) return false;
        }
        return writer.TryWriteClosingTag(0);
    }
}
