using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetTimeStamp CHOICE values.
/// <para>
/// BACnetTimeStamp ::= CHOICE {
///     time           [0] Time,            -- context primitive (4 bytes)
///     sequenceNumber [1] Unsigned,        -- context primitive (1-4 bytes)
///     dateTime       [2] BACnetDateTime   -- context constructed (Date + Time)
/// }
/// </para>
/// Choices [0] and [1] are context-tagged primitives.
/// Choice [2] is context-tagged constructed (opening/closing tags).
/// </summary>
public static class BacnetTimeStampCodec
{
    /// <summary>
    /// Attempts to decode a BACnetTimeStamp from the current reader position.
    /// Handles both context-primitive ([0],[1]) and context-constructed ([2]) encodings.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetTimeStamp timestamp)
    {
        timestamp = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific) return false;

        switch (tag.TagNumber)
        {
            case 0: // [0] Time — context-tagged primitive (4 bytes directly)
            {
                if (tag.IsOpeningTag)
                {
                    // Constructed form (some devices send this)
                    reader.TryReadTag(out _); // consume opening [0]
                    if (!reader.TryReadTag(out var timeTag) || timeTag.TagNumber != (byte)BacnetApplicationTags.Time)
                        return false;
                    if (!reader.TryReadBytes(4, out var tb)) return false;
                    if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(0)) return false;
                    timestamp = new BacnetTimeStamp(new BacnetTime(tb[0], tb[1], tb[2], tb[3]));
                }
                else
                {
                    // Primitive form: context tag 0, payload is raw time bytes
                    reader.TryReadTag(out _); // consume context tag
                    if (tag.LengthValueType != 4) return false;
                    if (!reader.TryReadBytes(4, out var tb)) return false;
                    timestamp = new BacnetTimeStamp(new BacnetTime(tb[0], tb[1], tb[2], tb[3]));
                }
                return true;
            }
            case 1: // [1] Unsigned — context-tagged primitive
            {
                if (tag.IsOpeningTag)
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadTag(out var uTag) || uTag.TagNumber != (byte)BacnetApplicationTags.UnsignedInt)
                        return false;
                    if (!reader.TryReadUnsigned(uTag.LengthValueType, out ulong seqVal)) return false;
                    if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(1)) return false;
                    timestamp = new BacnetTimeStamp((ushort)seqVal);
                }
                else
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong seqVal)) return false;
                    timestamp = new BacnetTimeStamp((ushort)seqVal);
                }
                return true;
            }
            case 2: // [2] BACnetDateTime — always constructed (opening/closing tags)
            {
                if (!tag.IsOpeningTag) return false;
                reader.TryReadTag(out _); // consume opening [2]

                // Date (Application tag 10, length 4)
                if (!reader.TryReadTag(out var dateTag) || dateTag.TagNumber != (byte)BacnetApplicationTags.Date)
                    return false;
                if (!reader.TryReadBytes(4, out var db)) return false;

                // Time (Application tag 11, length 4)
                if (!reader.TryReadTag(out var timeTag) || timeTag.TagNumber != (byte)BacnetApplicationTags.Time)
                    return false;
                if (!reader.TryReadBytes(4, out var tb)) return false;

                if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(2)) return false;

                var dt = new BacnetDateTime(
                    new BacnetDate(db[0], db[1], db[2], db[3]),
                    new BacnetTime(tb[0], tb[1], tb[2], tb[3])
                );
                timestamp = new BacnetTimeStamp(dt);
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>
    /// Encodes a BACnetTimeStamp into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetTimeStamp timestamp)
    {
        switch (timestamp.Choice)
        {
            case BacnetTimeStampChoice.Time:
            {
                if (!writer.TryWriteOpeningTag(0)) return false;
                if (!writer.TryWriteTime(timestamp.Time)) return false;
                if (!writer.TryWriteClosingTag(0)) return false;
                return true;
            }
            case BacnetTimeStampChoice.SequenceNumber:
            {
                if (!writer.TryWriteOpeningTag(1)) return false;
                if (!writer.TryWriteUnsigned(timestamp.SequenceNumber)) return false;
                if (!writer.TryWriteClosingTag(1)) return false;
                return true;
            }
            case BacnetTimeStampChoice.DateTime:
            {
                if (!writer.TryWriteOpeningTag(2)) return false;
                if (!writer.TryWriteDate(timestamp.DateTime.Date)) return false;
                if (!writer.TryWriteTime(timestamp.DateTime.Time)) return false;
                if (!writer.TryWriteClosingTag(2)) return false;
                return true;
            }
            default:
                return false;
        }
    }
}
