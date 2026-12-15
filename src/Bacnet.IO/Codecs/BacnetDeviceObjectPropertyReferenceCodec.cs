using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetDeviceObjectPropertyReference SEQUENCE values.
/// <para>
/// BACnetDeviceObjectPropertyReference ::= SEQUENCE {
///     objectIdentifier    [0] BACnetObjectIdentifier,
///     propertyIdentifier  [1] BACnetPropertyIdentifier,
///     propertyArrayIndex  [2] Unsigned OPTIONAL,
///     deviceIdentifier    [3] BACnetObjectIdentifier OPTIONAL
/// }
/// </para>
/// </summary>
public static class BacnetDeviceObjectPropertyReferenceCodec
{
    /// <summary>
    /// Attempts to decode a BACnetDeviceObjectPropertyReference from the current reader position.
    /// Expects the SEQUENCE body (usually context-tagged).
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetDeviceObjectPropertyReference reference)
    {
        reference = default;
        var backup = reader;

        // 1. [0] objectIdentifier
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

        // 2. [1] propertyIdentifier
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

        // 3. [2] propertyArrayIndex (Optional)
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

        // 4. [3] deviceIdentifier (Optional)
        BacnetObjectId? deviceId = null;
        if (reader.TryPeekTag(out nextTag) && nextTag.TagNumber == 3 && nextTag.IsContextSpecific && !nextTag.IsClosingTag)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadObjectId(out var did))
            {
                reader = backup;
                return false;
            }
            deviceId = did;
        }

        reference = new BacnetDeviceObjectPropertyReference(
            deviceId,
            objectId,
            (BacnetPropertyIdentifier)propId,
            arrayIndex
        );
        return true;
    }

    /// <summary>
    /// Encodes a BACnetDeviceObjectPropertyReference into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetDeviceObjectPropertyReference reference)
    {
        // [0] objectIdentifier
        if (!writer.TryWriteContextObjectId(0, reference.ObjectIdentifier)) return false;

        // [1] propertyIdentifier (Enumerated)
        if (!writer.TryWriteContextEnumerated(1, (uint)reference.PropertyIdentifier)) return false;

        // [2] propertyArrayIndex (Optional)
        if (reference.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, reference.PropertyArrayIndex.Value)) return false;
        }

        // [3] deviceIdentifier (Optional)
        if (reference.DeviceIdentifier.HasValue)
        {
            if (!writer.TryWriteContextObjectId(3, reference.DeviceIdentifier.Value)) return false;
        }

        return true;
    }

    /// <summary>
    /// Decodes a BACnetDeviceObjectPropertyReference that is wrapped in an opening/closing context tag.
    /// </summary>
    public static bool TryDecodeWrapped(ref BacnetReader reader, byte tagNumber, out BacnetDeviceObjectPropertyReference reference)
    {
        reference = default;
        if (!reader.TryReadOpeningTag(tagNumber)) return false;
        if (!TryDecode(ref reader, out reference)) return false;
        if (!reader.TryReadClosingTag(tagNumber)) return false;
        return true;
    }

    /// <summary>
    /// Encodes a BACnetDeviceObjectPropertyReference wrapped in an opening/closing context tag.
    /// </summary>
    public static bool TryEncodeWrapped(ref BacnetWriter writer, byte tagNumber, BacnetDeviceObjectPropertyReference reference)
    {
        if (!writer.TryWriteOpeningTag(tagNumber)) return false;
        if (!TryEncode(ref writer, reference)) return false;
        if (!writer.TryWriteClosingTag(tagNumber)) return false;
        return true;
    }
}
