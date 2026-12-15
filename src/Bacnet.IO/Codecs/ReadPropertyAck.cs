using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Property Acknowledgments (Complex-ACK).
/// </summary>
public static class ReadPropertyAck
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceAck.ReadProperty ack)
    {
        if (!writer.TryWriteContextObjectId(0, ack.ObjectIdentifier)) return false;
        if (!writer.TryWriteContextEnumerated(1, (uint)ack.PropertyIdentifier)) return false;
        
        if (ack.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, ack.PropertyArrayIndex.Value)) return false;
        }

        // The property value is wrapped in context-specific opening/closing tag [3]
        if (!writer.TryWriteOpeningTag(3)) return false;
        if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, ack.PropertyValue)) return false;
        if (!writer.TryWriteClosingTag(3)) return false;

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceAck.ReadProperty? ack)
    {
        ack = null;
        BacnetObjectId objId = default;
        uint propId = 0;
        uint? arrayIndex = null;
        BacnetValue propValue = default;

        bool hasObjId = false;
        bool hasPropId = false;
        bool hasPropValue = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsContextSpecific)
            {
                switch (tag.TagNumber)
                {
                    case 0:
                        if (!reader.TryReadObjectId(out objId)) return false;
                        hasObjId = true;
                        break;
                    case 1:
                        if (!reader.TryReadEnumerated(tag.LengthValueType, out propId)) return false;
                        hasPropId = true;
                        break;
                    case 2:
                        if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
                        arrayIndex = (uint)idx;
                        break;
                    case 3:
                        if (tag.LengthValueType != (uint)BacnetTagLengthConstants.OpeningTag)
                            return false;

                        if (!TryDecodePropertyValue(ref reader, (BacnetPropertyIdentifier)propId, out propValue))
                            return false;

                        hasPropValue = true;
                        break;
                    default:
                        if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                        break;
                }
            }
        }

        if (hasObjId && hasPropId && hasPropValue)
        {
            ack = new BacnetConfirmedServiceAck.ReadProperty(objId, (BacnetPropertyIdentifier)propId, propValue, arrayIndex);
            return true;
        }

        return false;
    }

    private static bool TryDecodePropertyValue(
        ref BacnetReader reader,
        BacnetPropertyIdentifier propertyId,
        out BacnetValue propertyValue)
    {
        propertyValue = default;
        var values = new List<BacnetValue>();
        int nesting = 0;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var innerTag))
                return false;

            if (innerTag.IsClosingTagOf(3) && nesting == 0)
            {
                reader.TryReadTag(out _);
                break;
            }

            if (nesting == 0 && !innerTag.IsClosingTag)
            {
                var ctxBackup = reader;
                if (BacnetContextValueCodec.TryDecode(ref reader, propertyId, out var ctxVal))
                {
                    values.Add(ctxVal!.Value);
                }
                else if (innerTag.Class == BacnetTagClass.Application)
                {
                    reader = ctxBackup;
                    if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var appVal))
                        return false;

                    values.Add(appVal);
                }
                else
                {
                    reader = ctxBackup;
                    if (innerTag.IsOpeningTag)
                        SkipConstructedValue(ref reader);
                    else
                    {
                        reader.TryReadTag(out _);
                        reader.TryReadBytes((int)innerTag.LengthValueType, out _);
                    }
                }
            }
            else
            {
                if (innerTag.IsOpeningTag) nesting++;
                else if (innerTag.IsClosingTag) nesting--;

                reader.TryReadTag(out _);
                if (!innerTag.IsOpeningTag && !innerTag.IsClosingTag)
                    reader.TryReadBytes((int)innerTag.LengthValueType, out _);
            }
        }

        if (values.Count == 0)
            return false;

        propertyValue = values.Count == 1
            ? values[0]
            : CombinePropertyValues(values);

        return true;
    }

    private static BacnetValue CombinePropertyValues(List<BacnetValue> values)
    {
        if (values.All(v => v.Tag == BacnetApplicationTags.ObjectId))
        {
            return new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                values.Select(v => (BacnetObjectId)v.RawValue!).ToArray());
        }

        if (values.All(v => v.Tag == BacnetApplicationTags.Enumerated))
        {
            return new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                values.Select(v => (BacnetPropertyIdentifier)Convert.ToUInt32(v.RawValue)).ToArray());
        }

        if (values.All(v => v.Tag == BacnetApplicationTags.UnsignedInt))
        {
            return new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                values.Select(v => Convert.ToUInt32(v.RawValue)).ToArray());
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, values.ToArray());
    }

    private static void SkipConstructedValue(ref BacnetReader reader)
    {
        if (!reader.TryReadTag(out var openTag) || !openTag.IsOpeningTag)
            return;

        int depth = 1;

        while (reader.RemainingBytes > 0 && depth > 0)
        {
            if (!reader.TryReadTag(out var tag))
                break;

            if (tag.IsOpeningTag) depth++;
            else if (tag.IsClosingTag) depth--;
            else
                reader.TryReadBytes((int)tag.LengthValueType, out _);
        }
    }
}
