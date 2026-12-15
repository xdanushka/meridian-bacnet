using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetSpecialEvent SEQUENCE values.
/// <para>
/// BACnetSpecialEvent ::= SEQUENCE { 
///     period CHOICE { 
///         calendar-entry [0] BACnetCalendarEntry, 
///         calendar-reference [1] BACnetObjectIdentifier 
///     }, 
///     list-of-time-values [2] SEQUENCE OF BACnetTimeValue, 
///     event-priority [3] Unsigned (1..16) 
/// }
/// </para>
/// </summary>
public static class BacnetSpecialEventCodec
{
    /// <summary>
    /// Attempts to decode a BACnetSpecialEvent from the current reader position.
    /// Handles the period CHOICE, the [2] sequence of time values, and the priority.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetSpecialEvent specialEvent)
    {
        specialEvent = default;
        var backup = reader;

        // 1. period CHOICE
        BacnetCalendarEntry? calendarEntry = null;
        BacnetObjectId? calendarReference = null;

        if (!reader.TryPeekTag(out var periodTag)) return false;

        if (periodTag.TagNumber == 0 && periodTag.IsContextSpecific && periodTag.IsOpeningTag)
        {
            // calendar-entry [0] (Constructed CHOICE)
            reader.TryReadTag(out _); // consume opening [0]
            if (BacnetCalendarEntryCodec.TryDecode(ref reader, out var ce))
            {
                if (reader.TryReadTag(out var closing) && closing.IsClosingTagOf(0))
                {
                    calendarEntry = ce;
                }
                else { reader = backup; return false; }
            }
            else { reader = backup; return false; }
        }
        else if (periodTag.TagNumber == 1 && periodTag.IsContextSpecific)
        {
            // calendar-reference [1] (Primitive ObjectId)
            reader.TryReadTag(out _);
            if (reader.TryReadObjectId(out var oid))
            {
                calendarReference = oid;
            }
            else { reader = backup; return false; }
        }
        else { return false; } // Choice not found

        // 2. list-of-time-values [2] SEQUENCE OF
        if (!reader.TryReadOpeningTag(2))
        {
            reader = backup;
            return false;
        }

        var timeValues = new List<BacnetTimeValue>();
        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var tag)) break;
            if (tag.IsClosingTagOf(2)) break;

            if (BacnetTimeValueCodec.TryDecode(ref reader, out var tv))
            {
                timeValues.Add(tv);
            }
            else
            {
                reader = backup;
                return false;
            }
        }

        if (!reader.TryReadClosingTag(2))
        {
            reader = backup;
            return false;
        }

        // 3. event-priority [3] Unsigned
        if (!reader.TryReadTag(out var priorityTag) || priorityTag.TagNumber != 3 || !priorityTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadUnsigned(priorityTag.LengthValueType, out ulong priority))
        {
            reader = backup;
            return false;
        }

        specialEvent = new BacnetSpecialEvent(
            calendarEntry,
            calendarReference,
            timeValues,
            (uint)priority
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetSpecialEvent into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetSpecialEvent specialEvent)
    {
        // 1. period CHOICE
        if (specialEvent.CalendarEntry.HasValue)
        {
            if (!writer.TryWriteOpeningTag(0)) return false;
            if (!BacnetCalendarEntryCodec.TryEncode(ref writer, specialEvent.CalendarEntry.Value)) return false;
            if (!writer.TryWriteClosingTag(0)) return false;
        }
        else if (specialEvent.CalendarReference.HasValue)
        {
            if (!writer.TryWriteContextObjectId(1, specialEvent.CalendarReference.Value)) return false;
        }
        else return false;

        // 2. list-of-time-values [2]
        if (!writer.TryWriteOpeningTag(2)) return false;
        foreach (var tv in specialEvent.TimeValues)
        {
            if (!BacnetTimeValueCodec.TryEncode(ref writer, tv)) return false;
        }
        if (!writer.TryWriteClosingTag(2)) return false;

        // 3. event-priority [3]
        return writer.TryWriteContextUnsigned(3, specialEvent.Priority);
    }
}
