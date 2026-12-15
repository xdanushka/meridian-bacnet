using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet ConfirmedTextMessage and UnconfirmedTextMessage
/// request bodies (ASHRAE 135 Clause 16.4 / 16.5).
/// </summary>
public static class TextMessageCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.ConfirmedTextMessage request)
    {
        bool hasClass = request.MessageClass.HasValue;
        bool isNumeric = hasClass && request.MessageClass!.Value.IsNumeric;
        uint numeric = hasClass ? request.MessageClass!.Value.Numeric : 0;
        string? character = hasClass ? request.MessageClass!.Value.Character : null;
        return TryEncodeBody(
            ref writer,
            request.TextMessageSourceDevice,
            hasClass,
            isNumeric,
            numeric,
            character,
            request.MessagePriority,
            request.Message);
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage request)
    {
        bool hasClass = request.MessageClass.HasValue;
        bool isNumeric = hasClass && request.MessageClass!.Value.IsNumeric;
        uint numeric = hasClass ? request.MessageClass!.Value.Numeric : 0;
        string? character = hasClass ? request.MessageClass!.Value.Character : null;
        return TryEncodeBody(
            ref writer,
            request.TextMessageSourceDevice,
            hasClass,
            isNumeric,
            numeric,
            character,
            request.MessagePriority,
            request.Message);
    }

    public static bool TryDecodeConfirmed(ref BacnetReader reader, out BacnetConfirmedServiceRequest.ConfirmedTextMessage? request)
    {
        request = null;
        if (!TryDecodeBody(ref reader, out var source, out var hasClass, out var isNumeric, out var numeric, out var character, out var priority, out var message))
            return false;

        BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice? messageClass = null;
        if (hasClass)
        {
            messageClass = isNumeric
                ? BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromNumeric(numeric)
                : BacnetConfirmedServiceRequest.ConfirmedTextMessage.MessageClassChoice.FromCharacter(character!);
        }

        request = new BacnetConfirmedServiceRequest.ConfirmedTextMessage(source, priority, message, messageClass);
        return true;
    }

    public static bool TryDecodeUnconfirmed(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage? request)
    {
        request = null;
        if (!TryDecodeBody(ref reader, out var source, out var hasClass, out var isNumeric, out var numeric, out var character, out var priority, out var message))
            return false;

        BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice? messageClass = null;
        if (hasClass)
        {
            messageClass = isNumeric
                ? BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice.FromNumeric(numeric)
                : BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice.FromCharacter(character!);
        }

        request = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(source, priority, message, messageClass);
        return true;
    }

    private static bool TryEncodeBody(
        ref BacnetWriter writer,
        BacnetObjectId sourceDevice,
        bool hasClass,
        bool isNumeric,
        uint numeric,
        string? character,
        BacnetMessagePriority priority,
        string message)
    {
        if (!writer.TryWriteContextObjectId(0, sourceDevice)) return false;

        if (hasClass)
        {
            if (!writer.TryWriteOpeningTag(1)) return false;
            if (isNumeric)
            {
                if (!writer.TryWriteContextUnsigned(0, numeric)) return false;
            }
            else
            {
                if (character == null) return false;
                if (!writer.TryWriteContextCharacterString(1, character)) return false;
            }
            if (!writer.TryWriteClosingTag(1)) return false;
        }

        if (!writer.TryWriteContextEnumerated(2, (uint)priority)) return false;
        if (!writer.TryWriteContextCharacterString(3, message)) return false;
        return true;
    }

    private static bool TryDecodeBody(
        ref BacnetReader reader,
        out BacnetObjectId sourceDevice,
        out bool hasClass,
        out bool isNumeric,
        out uint numeric,
        out string? character,
        out BacnetMessagePriority priority,
        out string message)
    {
        sourceDevice = default;
        hasClass = false;
        isNumeric = false;
        numeric = 0;
        character = null;
        priority = default;
        message = string.Empty;

        if (!reader.TryReadContextObjectId(0, out sourceDevice)) return false;

        if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag && tag.TagNumber == 1)
        {
            if (!reader.TryReadOpeningTag(1)) return false;
            if (!reader.TryReadTag(out tag) || !tag.IsContextSpecific || tag.IsOpeningTag || tag.IsClosingTag)
                return false;

            if (tag.TagNumber == 0)
            {
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong n)) return false;
                hasClass = true;
                isNumeric = true;
                numeric = (uint)n;
            }
            else if (tag.TagNumber == 1)
            {
                if (!reader.TryReadCharacterString(tag.LengthValueType, out character)) return false;
                hasClass = true;
                isNumeric = false;
            }
            else
            {
                return false;
            }

            if (!reader.TryReadClosingTag(1)) return false;
        }

        if (!reader.TryReadContextEnumerated(2, out uint prio)) return false;
        priority = (BacnetMessagePriority)prio;
        if (!reader.TryReadContextCharacterString(3, out message)) return false;
        return true;
    }
}
