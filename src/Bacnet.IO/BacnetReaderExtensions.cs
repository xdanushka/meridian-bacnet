using System;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// Helper extensions for reading context-tagged primitives from a BacnetReader.
/// </summary>
public static class BacnetReaderExtensions
{
    public static bool TryReadContextUnsigned(ref this BacnetReader reader, byte tagNumber, out ulong value)
    {
        value = 0;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsOpeningTag || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadUnsigned(tag.LengthValueType, out value);
    }

    public static bool TryReadContextSigned(ref this BacnetReader reader, byte tagNumber, out long value)
    {
        value = 0;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsOpeningTag || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadSigned(tag.LengthValueType, out value);
    }

    public static bool TryReadContextReal(ref this BacnetReader reader, byte tagNumber, out float value)
    {
        value = 0;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.LengthValueType != 4)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadReal(out value);
    }

    public static bool TryReadContextDouble(ref this BacnetReader reader, byte tagNumber, out double value)
    {
        value = 0;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.LengthValueType != 8)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadDouble(out value);
    }

    public static bool TryReadContextEnumerated(ref this BacnetReader reader, byte tagNumber, out uint value)
    {
        value = 0;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsOpeningTag || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadEnumerated(tag.LengthValueType, out value);
    }

    public static bool TryReadContextBoolean(ref this BacnetReader reader, byte tagNumber, out bool value)
    {
        value = false;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        if (tag.LengthValueType == 1)
        {
            if (!reader.TryReadBytes(1, out var b))
                return false;
            value = b[0] != 0;
            return true;
        }

        value = tag.LengthValueType != 0;
        return true;
    }
    
    public static bool TryReadCharacterString(ref this BacnetReader reader, out string value)
    {
        value = string.Empty;
        if (!reader.TryReadTag(out var tag)) return false;
        return reader.TryReadCharacterString(tag.LengthValueType, out value);
    }

    public static bool TryReadEnumerated(ref this BacnetReader reader, out uint value)
    {
        value = 0;
        if (!reader.TryReadTag(out var tag)) return false;
        return reader.TryReadEnumerated(tag.LengthValueType, out value);
    }

    public static bool TryReadContextTime(ref this BacnetReader reader, byte tagNumber, out BacnetTime time)
    {
        time = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.LengthValueType != 4)
            return false;

        reader.TryReadTag(out _);
        if (!reader.TryReadBytes(4, out var b)) return false;
        time = new BacnetTime(b[0], b[1], b[2], b[3]);
        return true;
    }

    public static bool TryReadContextBitString(ref this BacnetReader reader, byte tagNumber, out BacnetBitString bitString)
    {
        bitString = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsOpeningTag || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        if (tag.LengthValueType == 0) return false;
        if (!reader.TryReadBytes((int)tag.LengthValueType, out var b)) return false;
        bitString = BacnetBitString.FromWireBytes(b[0], b.Slice(1));
        return true;
    }

    public static bool TryReadContextCharacterString(ref this BacnetReader reader, byte tagNumber, out string value)
    {
        value = string.Empty;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadCharacterString(tag.LengthValueType, out value);
    }

    public static bool TryReadContextObjectId(ref this BacnetReader reader, byte tagNumber, out BacnetObjectId objectId)
    {
        objectId = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != tagNumber || tag.IsOpeningTag || tag.IsClosingTag)
            return false;

        reader.TryReadTag(out _);
        return reader.TryReadObjectId(out objectId);
    }
}

