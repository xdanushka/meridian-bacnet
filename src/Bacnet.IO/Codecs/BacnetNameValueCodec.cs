using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetNameValue SEQUENCE values.
/// <para>
/// BACnetNameValue ::= SEQUENCE {
///     name   [0] CharacterString,
///     value  ABSTRACT-SYNTAX.&amp;Type OPTIONAL
///            -- value is limited to primitive datatypes and BACnetDateTime
/// }
/// </para>
/// </summary>
public static class BacnetNameValueCodec
{
    /// <summary>
    /// Attempts to decode a BACnetNameValue from the current reader position.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetNameValue result)
    {
        result = default;
        var backup = reader;

        // 1. [0] name
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadCharacterString(tag.LengthValueType, out string name))
        {
            reader = backup;
            return false;
        }

        // 2. value (optional ABSTRACT-SYNTAX.&Type primitive or BACnetDateTime)
        BacnetValue? val = null;
        if (reader.TryPeekTag(out var valTag) && !valTag.IsContextSpecific)
        {
            // A value tag is present — it must parse, or the whole decode fails.
            // Falling through silently here would mask malformed/unsupported data
            // as "no value present".
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var parsedValue))
            {
                reader = backup;
                return false;
            }
            val = parsedValue;
        }

        result = new BacnetNameValue(name, val);
        return true;
    }

    /// <summary>
    /// Encodes a BACnetNameValue into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetNameValue value)
    {
        // [0] name
        if (!writer.TryWriteContextCharacterString(0, value.Name)) return false;

        // value (optional)
        if (value.Value.HasValue)
        {
            if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, value.Value.Value)) return false;
        }

        return true;
    }

    /// <summary>
    /// Decodes a BACnetNameValue wrapped in an opening/closing context tag.
    /// </summary>
    public static bool TryDecodeWrapped(ref BacnetReader reader, byte tagNumber, out BacnetNameValue result)
    {
        result = default;
        var backup = reader;

        if (!reader.TryReadOpeningTag(tagNumber)) { reader = backup; return false; }
        if (!TryDecode(ref reader, out result)) { reader = backup; return false; }
        if (!reader.TryReadClosingTag(tagNumber)) { reader = backup; return false; }
        return true;
    }

    /// <summary>
    /// Encodes a BACnetNameValue wrapped in an opening/closing context tag.
    /// </summary>
    public static bool TryEncodeWrapped(ref BacnetWriter writer, byte tagNumber, BacnetNameValue value)
    {
        var backup = writer; // assumes BacnetWriter is a value/ref struct like BacnetReader

        if (!writer.TryWriteOpeningTag(tagNumber)) { writer = backup; return false; }
        if (!TryEncode(ref writer, value)) { writer = backup; return false; }
        if (!writer.TryWriteClosingTag(tagNumber)) { writer = backup; return false; }
        return true;
    }
}
