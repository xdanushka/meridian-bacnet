using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetPropertyValue (ASHRAE 135 Clause 21),
/// used by WritePropertyMultiple and CreateObject listOfInitialValues.
/// </summary>
public static class BacnetPropertyValueCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetPropertyValue propValue)
    {
        if (!writer.TryWriteContextEnumerated(0, (uint)propValue.PropertyIdentifier)) return false;

        if (propValue.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(1, propValue.PropertyArrayIndex.Value)) return false;
        }

        if (!writer.TryWriteOpeningTag(2)) return false;

        var values = propValue.Values.Span;
        for (int i = 0; i < values.Length; i++)
        {
            if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, values[i])) return false;
        }

        if (!writer.TryWriteClosingTag(2)) return false;

        if (propValue.Priority.HasValue && propValue.Priority.Value != BacnetPriority.None)
        {
            if (!writer.TryWriteContextUnsigned(3, (uint)propValue.Priority.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetPropertyValue propVal)
    {
        propVal = default;
        uint propRaw = 0;
        uint? arrayIndex = null;
        BacnetPriority? priority = null;

        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadEnumerated(tag.LengthValueType, out propRaw)) return false;
        var propertyId = (BacnetPropertyIdentifier)propRaw;

        if (reader.TryPeekTag(out tag) && tag.TagNumber == 1 && tag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
            arrayIndex = (uint)idx;
        }

        if (!reader.TryReadTag(out tag) || tag.TagNumber != 2 || !tag.IsOpeningTag) return false;

        var valuesList = new List<BacnetValue>();
        if (BacnetContextValueCodec.HasDecoder(propertyId))
        {
            if (propertyId == BacnetPropertyIdentifier.WeeklySchedule && arrayIndex.HasValue)
            {
                if (!BacnetDailyScheduleCodec.TryDecode(ref reader, out var daily)) return false;
                valuesList.Add(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, daily));
            }
            else
            {
                if (!BacnetContextValueCodec.TryDecode(ref reader, propertyId, out var decoded) || !decoded.HasValue)
                    return false;
                valuesList.Add(decoded.Value);
            }
        }
        else
        {
            while (reader.RemainingBytes > 0)
            {
                if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(2))
                {
                    break;
                }

                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val)) return false;
                valuesList.Add(val);
            }
        }

        if (!reader.TryReadTag(out tag) || tag.TagNumber != 2 || !tag.IsClosingTag) return false;

        if (reader.TryPeekTag(out tag) && tag.TagNumber == 3 && tag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong prio)) return false;
            priority = (BacnetPriority)prio;
        }

        var propRef = arrayIndex.HasValue
            ? new BacnetPropertyReference(propertyId, arrayIndex.Value)
            : new BacnetPropertyReference(propertyId);

        propVal = new BacnetPropertyValue(propRef, valuesList.ToArray(), priority);
        return true;
    }
}
