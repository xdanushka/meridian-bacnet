using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetObjectPropertyReference SEQUENCE values.
/// <para>
/// BACnetObjectPropertyReference ::= SEQUENCE {
///     objectIdentifier    [0] BACnetObjectIdentifier,
///     propertyIdentifier  [1] BACnetPropertyIdentifier,
///     propertyArrayIndex  [2] Unsigned OPTIONAL
/// }
/// </para>
/// </summary>
public static class BacnetObjectPropertyReferenceCodec
{
    /// <summary>
    /// Attempts to decode a BACnetObjectPropertyReference from the current reader position.
    /// Supports both context-tagged primitives ([0],[1],[2]) and their associated data.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetObjectPropertyReference reference)
    {
        reference = default;
        var backup = reader;

        // 1. [0] objectIdentifier (4-byte context tag 0)
        if (!reader.TryReadTag(out var objTag) || objTag.TagNumber != 0 || !objTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadObjectId(out var objectId))
        {
            reader = backup;
            return false;
        }

        // 2. [1] propertyIdentifier (Enumerated context tag 1)
        if (!reader.TryReadTag(out var propTag) || propTag.TagNumber != 1 || !propTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadUnsigned(propTag.LengthValueType, out ulong propId))
        {
            reader = backup;
            return false;
        }

        // 3. [2] propertyArrayIndex (Optional context tag 2)
        uint? arrayIndex = null;
        if (reader.TryPeekTag(out var nextTag) && nextTag.TagNumber == 2 && nextTag.IsContextSpecific && !nextTag.IsClosingTag)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(nextTag.LengthValueType, out ulong ai))
            {
                reader = backup;
                return false;
            }
            arrayIndex = (uint)ai;
        }

        reference = new BacnetObjectPropertyReference(
            objectId,
            (BacnetPropertyIdentifier)propId,
            arrayIndex
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetObjectPropertyReference into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetObjectPropertyReference reference)
    {
        // [0] objectIdentifier
        if (!writer.TryWriteContextObjectId(0, reference.ObjectIdentifier)) return false;

        // [1] propertyIdentifier (Enumerated)
        if (!writer.TryWriteContextUnsigned(1, (uint)reference.PropertyIdentifier)) return false;

        // [2] propertyArrayIndex (Optional)
        if (reference.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, reference.PropertyArrayIndex.Value)) return false;
        }

        return true;
    }
}
