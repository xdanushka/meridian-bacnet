using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetDateTime SEQUENCE values.
/// <para>
/// BACnetDateTime ::= SEQUENCE {
///     date  Date,
///     time  Time
/// }
/// </para>
/// </summary>
public static class BacnetDateTimeCodec
{
    /// <summary>
    /// Attempts to decode a BACnetDateTime from the current reader position.
    /// Expects a Date application tag followed by a Time application tag.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetDateTime dateTime)
    {
        dateTime = default;
        var backup = reader;

        // 1. Date (Application Tag 10, length 4)
        if (!reader.TryReadTag(out var dateTag) || dateTag.TagNumber != (byte)BacnetApplicationTags.Date || dateTag.Class != BacnetTagClass.Application)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadBytes(4, out var db))
        {
            reader = backup;
            return false;
        }

        // 2. Time (Application Tag 11, length 4)
        if (!reader.TryReadTag(out var timeTag) || timeTag.TagNumber != (byte)BacnetApplicationTags.Time || timeTag.Class != BacnetTagClass.Application)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadBytes(4, out var tb))
        {
            reader = backup;
            return false;
        }

        dateTime = new BacnetDateTime(
            new BacnetDate(db[0], db[1], db[2], db[3]),
            new BacnetTime(tb[0], tb[1], tb[2], tb[3])
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetDateTime into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetDateTime dateTime)
    {
        if (!writer.TryWriteDate(dateTime.Date)) return false;
        if (!writer.TryWriteTime(dateTime.Time)) return false;
        return true;
    }
}
