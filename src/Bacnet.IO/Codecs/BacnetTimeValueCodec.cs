using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetTimeValue values.
/// <para>
/// BACnetTimeValue ::= SEQUENCE {
///     time    Time,
///     value   ABSTRACT-SYNTAX.&amp;Type
/// }
/// </para>
/// </summary>
public static class BacnetTimeValueCodec
{
    /// <summary>
    /// Attempts to decode a BACnetTimeValue from the current reader position.
    /// Expects an application-tagged Time followed by any application-tagged value.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetTimeValue timeValue)
    {
        timeValue = default;
        var backup = reader;

        // 1. time Time (Application Tag 11, length 4)
        if (!reader.TryReadTag(out var timeTag) || timeTag.TagNumber != (byte)BacnetApplicationTags.Time || timeTag.Class != BacnetTagClass.Application)
        {
            return false;
        }
        if (!reader.TryReadBytes(4, out var timeBytes)) return false;
        var time = new BacnetTime(timeBytes[0], timeBytes[1], timeBytes[2], timeBytes[3]);

        // 2. value Any (Decoded via BacnetValueCodec)
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val))
        {
            reader = backup;
            return false;
        }

        timeValue = new BacnetTimeValue(time, val);
        return true;
    }

    /// <summary>
    /// Encodes a BACnetTimeValue into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetTimeValue timeValue)
    {
        if (!writer.TryWriteTime(timeValue.Time)) return false;
        return BacnetValueCodec.TryWriteApplicationValue(ref writer, timeValue.Value);
    }
}
