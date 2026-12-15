using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetDateRange SEQUENCE values.
/// <para>
/// BACnetDateRange ::= SEQUENCE {
///     startDate   Date,
///     endDate     Date
/// }
/// </para>
/// </summary>
public static class BacnetDateRangeCodec
{
    /// <summary>
    /// Attempts to decode a BACnetDateRange from the current reader position.
    /// Expects two application-tagged Date values.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetDateRange dateRange)
    {
        dateRange = default;
        var backup = reader;

        // 1. Decode startDate Date (Could be Application Tag 10 or Context-tagged [0])
        if (!reader.TryReadTag(out var startTag))
        {
            reader = backup;
            return false;
        }

        bool startIsContext = startTag.IsContextSpecific && startTag.TagNumber == 0;
        if (!startIsContext && (startTag.TagNumber != (byte)BacnetApplicationTags.Date || startTag.Class != BacnetTagClass.Application))
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadBytes(4, out var startBytes))
        {
            reader = backup;
            return false;
        }

        // 2. Decode endDate Date (Could be Application Tag 10 or Context-tagged [1])
        if (!reader.TryReadTag(out var endTag))
        {
            reader = backup;
            return false;
        }

        bool endIsContext = endTag.IsContextSpecific && endTag.TagNumber == 1;
        if (!endIsContext && (endTag.TagNumber != (byte)BacnetApplicationTags.Date || endTag.Class != BacnetTagClass.Application))
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadBytes(4, out var endBytes))
        {
            reader = backup;
            return false;
        }

        dateRange = new BacnetDateRange(
            new BacnetDate(startBytes[0], startBytes[1], startBytes[2], startBytes[3]),
            new BacnetDate(endBytes[0], endBytes[1], endBytes[2], endBytes[3])
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetDateRange into the writer buffer as a sequence of application tags.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetDateRange dateRange)
    {
        if (!writer.TryWriteDate(dateRange.StartDate)) return false;
        if (!writer.TryWriteDate(dateRange.EndDate)) return false;
        return true;
    }
}
