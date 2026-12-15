using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetCalendarEntry CHOICE values.
/// <para>
/// BACnetCalendarEntry ::= CHOICE { 
///     date [0] Date, 
///     dateRange [1] BACnetDateRange, 
///     weekNDay [2] BACnetWeekNDay 
/// }
/// </para>
/// </summary>
public static class BacnetCalendarEntryCodec
{
    /// <summary>
    /// Attempts to decode a BACnetCalendarEntry from the current reader position.
    /// Handles context-primitive ([0],[2]) and context-constructed ([1]) encodings.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetCalendarEntry entry)
    {
        entry = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific) return false;

        switch (tag.TagNumber)
        {
            case 0: // [0] Date
            {
                reader.TryReadTag(out _);
                if (tag.LengthValueType != 4) return false;
                if (!reader.TryReadBytes(4, out var b)) return false;
                entry = new BacnetCalendarEntry(new BacnetDate(b[0], b[1], b[2], b[3]));
                return true;
            }
            case 1: // [1] DateRange (Constructed)
            {
                if (!tag.IsOpeningTag) return false;
                reader.TryReadTag(out _); // consume opening tag
                if (BacnetDateRangeCodec.TryDecode(ref reader, out var range))
                {
                    if (reader.TryReadTag(out var closing) && closing.IsClosingTagOf(1))
                    {
                        entry = new BacnetCalendarEntry(range);
                        return true;
                    }
                }
                return false;
            }
            case 2: // [2] WeekNDay (OctetString 3 bytes)
            {
                reader.TryReadTag(out _);
                if (BacnetWeekNDayCodec.TryDecode(ref reader, tag.LengthValueType, out var weekNDay))
                {
                    entry = new BacnetCalendarEntry(weekNDay);
                    return true;
                }
                return false;
            }
            default:
                return false;
        }
    }

    /// <summary>
    /// Encodes a BACnetCalendarEntry into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetCalendarEntry entry)
    {
        switch (entry.Choice)
        {
            case BacnetCalendarEntryChoice.Date:
            {
                if (!writer.TryWriteContextDate(0,entry.Date)) return false;
                return true;
            }
            case BacnetCalendarEntryChoice.DateRange:
            {
                if (!writer.TryWriteOpeningTag(1)) return false;
                if (!BacnetDateRangeCodec.TryEncode(ref writer, entry.DateRange)) return false;
                if (!writer.TryWriteClosingTag(1)) return false;
                return true;
            }
            case BacnetCalendarEntryChoice.WeekNDay:
            {
                if (!writer.TryWriteContextTag(2, 3)) return false;
                if (!BacnetWeekNDayCodec.TryEncode(ref writer, entry.WeekNDay)) return false;
                return true;
            }
            default:
                return false;
        }
    }
}
