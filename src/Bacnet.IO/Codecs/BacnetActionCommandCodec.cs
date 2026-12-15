using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BacnetActionCommand SEQUENCE values.
/// <para>
/// BACnetActionCommand ::= SEQUENCE {
///     deviceIdentifier    [0] BACnetObjectIdentifier OPTIONAL,
///     objectIdentifier    [1] BACnetObjectIdentifier,
///     propertyIdentifier  [2] BACnetPropertyIdentifier,
///     propertyArrayIndex  [3] Unsigned OPTIONAL,
///     propertyValue       [4] ABSTRACT-SYNTAX.&Type,
///     priority            [5] Unsigned (1..16) OPTIONAL,
///     postDelay           [6] Unsigned OPTIONAL,
///     quitOnFailure       [7] BOOLEAN,
///     writeSuccessful     [8] BOOLEAN
/// }
/// </para>
/// </summary>
public static class BacnetActionCommandCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetActionCommand command)
    {
        command = default;
        var backup = reader;

        // [0] deviceIdentifier OPTIONAL
        BacnetObjectId? deviceId = null;
        if (reader.TryPeekTag(out var nextTag) && nextTag.TagNumber == 0 && nextTag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadObjectId(out var did))
            {
                reader = backup;
                return false;
            }
            deviceId = did;
        }

        // [1] objectIdentifier
        if (!reader.TryReadTag(out var objTag) || objTag.TagNumber != 1 || !objTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadObjectId(out var objectId))
        {
            reader = backup;
            return false;
        }

        // [2] propertyIdentifier
        if (!reader.TryReadTag(out var propTag) || propTag.TagNumber != 2 || !propTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadUnsigned(propTag.LengthValueType, out ulong propId))
        {
            reader = backup;
            return false;
        }

        // [3] propertyArrayIndex OPTIONAL
        uint? arrayIndex = null;
        if (reader.TryPeekTag(out nextTag) && nextTag.TagNumber == 3 && nextTag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(nextTag.LengthValueType, out ulong ai))
            {
                reader = backup;
                return false;
            }
            arrayIndex = (uint)ai;
        }

        // [4] propertyValue - ANY (wrapped in context tag [4])
        if (!reader.TryReadOpeningTag(4))
        {
            reader = backup;
            return false;
        }

        BacnetValue propertyValue;
        var propIdentifier = (BacnetPropertyIdentifier)propId;
        if (BacnetContextValueCodec.HasDecoder(propIdentifier))
        {
            if (!BacnetContextValueCodec.TryDecode(ref reader, propIdentifier, out var val) || val == null)
            {
                reader = backup;
                return false;
            }
            propertyValue = val.Value;
        }
        else
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val))
            {
                reader = backup;
                return false;
            }
            propertyValue = val;
        }

        if (!reader.TryReadClosingTag(4))
        {
            reader = backup;
            return false;
        }

        // [5] priority OPTIONAL
        BacnetPriority? priority = null;
        if (reader.TryPeekTag(out nextTag) && nextTag.TagNumber == 5 && nextTag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(nextTag.LengthValueType, out ulong prio))
            {
                reader = backup;
                return false;
            }
            priority = (BacnetPriority)prio;
        }

        // [6] postDelay OPTIONAL
        uint? postDelay = null;
        if (reader.TryPeekTag(out nextTag) && nextTag.TagNumber == 6 && nextTag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(nextTag.LengthValueType, out ulong delay))
            {
                reader = backup;
                return false;
            }
            postDelay = (uint)delay;
        }

        // [7] quitOnFailure
        if (!reader.TryReadContextBoolean(7, out bool quitOnFailure))
        {
            reader = backup;
            return false;
        }

        // [8] writeSuccessful
        if (!reader.TryReadContextBoolean(8, out bool writeSuccessful))
        {
            reader = backup;
            return false;
        }

        command = new BacnetActionCommand(
            objectId,
            propIdentifier,
            propertyValue,
            quitOnFailure,
            writeSuccessful,
            deviceId,
            arrayIndex,
            priority,
            postDelay
        );
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetActionCommand command)
    {
        // [0] deviceIdentifier OPTIONAL
        if (command.DeviceIdentifier.HasValue)
        {
            if (!writer.TryWriteContextObjectId(0, command.DeviceIdentifier.Value)) return false;
        }

        // [1] objectIdentifier
        if (!writer.TryWriteContextObjectId(1, command.ObjectIdentifier)) return false;

        // [2] propertyIdentifier
        if (!writer.TryWriteContextUnsigned(2, (uint)command.PropertyIdentifier)) return false;

        // [3] propertyArrayIndex OPTIONAL
        if (command.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(3, command.PropertyArrayIndex.Value)) return false;
        }

        // [4] propertyValue ANY - wrapped in context tag [4]
        if (!writer.TryWriteOpeningTag(4)) return false;
        if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, command.PropertyValue)) return false;
        if (!writer.TryWriteClosingTag(4)) return false;

        // [5] priority OPTIONAL
        if (command.Priority.HasValue && command.Priority.Value != BacnetPriority.None)
        {
            if (!writer.TryWriteContextUnsigned(5, (uint)command.Priority.Value)) return false;
        }

        // [6] postDelay OPTIONAL
        if (command.PostDelay.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(6, command.PostDelay.Value)) return false;
        }

        // [7] quitOnFailure
        if (!writer.TryWriteBooleanContext(7, command.QuitOnFailure)) return false;

        // [8] writeSuccessful
        if (!writer.TryWriteBooleanContext(8, command.WriteSuccessful)) return false;

        return true;
    }
}
