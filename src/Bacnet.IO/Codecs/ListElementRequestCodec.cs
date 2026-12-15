using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Shared encode/decode for AddListElement and RemoveListElement requests
/// (ASHRAE 135 Clauses 15.6 / 15.7).
/// </summary>
internal static class ListElementRequestCodec
{
    public static bool TryEncode(
        ref BacnetWriter writer,
        BacnetObjectId objectIdentifier,
        BacnetPropertyIdentifier propertyIdentifier,
        uint? propertyArrayIndex,
        ReadOnlyMemory<BacnetValue> listOfElements)
    {
        if (!writer.TryWriteContextObjectId(0, objectIdentifier)) return false;
        if (!writer.TryWriteContextEnumerated(1, (uint)propertyIdentifier)) return false;

        if (propertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, propertyArrayIndex.Value)) return false;
        }

        if (!writer.TryWriteOpeningTag(3)) return false;
        var elements = listOfElements.Span;
        for (int i = 0; i < elements.Length; i++)
        {
            if (!TryWriteElement(ref writer, elements[i])) return false;
        }

        return writer.TryWriteClosingTag(3);
    }

    public static bool TryDecode(
        ref BacnetReader reader,
        out BacnetObjectId objectIdentifier,
        out BacnetPropertyIdentifier propertyIdentifier,
        out uint? propertyArrayIndex,
        out BacnetValue[] listOfElements)
    {
        objectIdentifier = default;
        propertyIdentifier = default;
        propertyArrayIndex = null;
        listOfElements = Array.Empty<BacnetValue>();

        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out objectIdentifier)) return false;

        if (!reader.TryReadTag(out tag) || tag.TagNumber != 1 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadEnumerated(tag.LengthValueType, out uint propRaw)) return false;
        propertyIdentifier = (BacnetPropertyIdentifier)propRaw;

        if (reader.TryPeekTag(out tag) && tag.TagNumber == 2 && tag.IsContextSpecific && !tag.IsOpeningTag && !tag.IsClosingTag)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
            propertyArrayIndex = (uint)idx;
        }

        if (!reader.TryReadOpeningTag(3)) return false;

        var values = new List<BacnetValue>();
        if (IsConstructedListProperty(propertyIdentifier))
        {
            if (!BacnetContextValueCodec.TryDecode(ref reader, propertyIdentifier, out var decoded) || !decoded.HasValue)
                return false;

            SplitDecodedList(decoded.Value, values);
        }
        else
        {
            while (reader.RemainingBytes > 0)
            {
                if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(3))
                    break;

                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val)) return false;
                values.Add(val);
            }
        }

        if (!reader.TryReadClosingTag(3)) return false;

        listOfElements = values.ToArray();
        return true;
    }

    private static bool IsConstructedListProperty(BacnetPropertyIdentifier propertyId) =>
        propertyId is BacnetPropertyIdentifier.DateList
            or BacnetPropertyIdentifier.RecipientList
            or BacnetPropertyIdentifier.ExceptionSchedule;

    private static bool TryWriteElement(ref BacnetWriter writer, BacnetValue value)
    {
        return value.RawValue switch
        {
            BacnetCalendarEntry entry => BacnetCalendarEntryCodec.TryEncode(ref writer, entry),
            BacnetDestination dest => BacnetDestinationCodec.TryEncode(ref writer, dest),
            BacnetSpecialEvent ev => BacnetSpecialEventCodec.TryEncode(ref writer, ev),
            _ => BacnetValueCodec.TryWriteApplicationValue(ref writer, value)
        };
    }

    private static void SplitDecodedList(BacnetValue decoded, List<BacnetValue> values)
    {
        switch (decoded.RawValue)
        {
            case BacnetCalendarEntry[] entries:
                foreach (var entry in entries)
                    values.Add(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entry));
                break;
            case BacnetDestination[] destinations:
                foreach (var dest in destinations)
                    values.Add(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, dest));
                break;
            case BacnetSpecialEvent[] events:
                foreach (var ev in events)
                    values.Add(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, ev));
                break;
            default:
                values.Add(decoded);
                break;
        }
    }
}
