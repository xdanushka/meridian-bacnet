using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Write-Property requests.
/// Defined in ASHRAE 135 Clause 15.10.
/// </summary>
public static class WriteProperty
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.WriteProperty request)
    {
        // [0] object-identifier
        if (!writer.TryWriteContextObjectId(0, request.ObjectIdentifier)) return false;

        // [1] property-identifier
        if (!writer.TryWriteContextEnumerated(1, (uint)request.PropertyIdentifier)) return false;

        // [2] property-array-index (OPTIONAL)
        if (request.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, request.PropertyArrayIndex.Value)) return false;
        }

        // [3] property-value
        // Opening tag [3], then Application Tagged value, then Closing tag [3]
        if (!writer.TryWriteOpeningTag(3)) return false;
        if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, request.PropertyValue)) return false;
        if (!writer.TryWriteClosingTag(3)) return false;

        // [4] priority (OPTIONAL)
        if (request.Priority.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(4, (byte)request.Priority.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.WriteProperty? request)
    {
        request = null;
        BacnetObjectId objId = default;
        BacnetPropertyIdentifier propId = default;
        uint? arrayIndex = null;
        BacnetValue? val = null;
        BacnetPriority? priority = null;

        // [0] object-identifier
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out objId)) return false;

        // [1] property-identifier
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 1 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadEnumerated(tag.LengthValueType, out uint propRaw)) return false;
        propId = (BacnetPropertyIdentifier)propRaw;

        // [2] property-array-index (OPTIONAL)
        if (reader.TryPeekTag(out tag) && tag.TagNumber == 2 && tag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
            arrayIndex = (uint)idx;
        }

        // [3] property-value
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 3 || !tag.IsOpeningTag) return false;

        // Constructed/complex properties (Tags, WeeklySchedule, address bindings, etc.)
        // cannot be parsed as a single application-tagged primitive � route through
        // the same property-aware decoder used for ReadProperty-ACK values.
        if (BacnetContextValueCodec.HasDecoder(propId))
        {
            if (propId == BacnetPropertyIdentifier.WeeklySchedule && arrayIndex.HasValue)
            {
                if (BacnetDailyScheduleCodec.TryDecode(ref reader, out var daily))
                {
                    val = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, daily);
                }
                else
                {
                    return false;
                }
            }
            else
            {
                if (!BacnetContextValueCodec.TryDecode(ref reader, propId, out val)) return false;
            }
        }
        else
        {
            // Most common case: a single value (scalar property, or a whole-array write
            // that happens to have exactly one element, or an indexed single-element write).
            var beforeValue = reader;
            if (BacnetValueCodec.TryReadApplicationValue(ref reader, out var singleVal)
                && reader.TryPeekTag(out var maybeClosing)
                && maybeClosing.IsContextSpecific && maybeClosing.TagNumber == 3 && maybeClosing.IsClosingTag)
            {
                val = singleVal;
            }
            else
            {
                // Whole-array write of primitive elements (e.g. CharacterString[N] written flat,
                // as seen from BOSS for event-message-texts-config): read application-tagged
                // values until the [3] closing tag.
                reader = beforeValue;
                var values = new List<BacnetValue>();

                while (reader.RemainingBytes > 0)
                {
                    if (reader.TryPeekTag(out var peek) && peek.IsContextSpecific && peek.TagNumber == 3 && peek.IsClosingTag)
                        break;

                    if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var elem)) return false;
                    values.Add(elem);
                }

                if (values.Count == 0) return false;

                val = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, values.ToArray());
            }
        }

        if (!reader.TryReadTag(out tag) || tag.TagNumber != 3 || !tag.IsClosingTag) return false;

        // [4] priority (OPTIONAL)
        if (reader.TryPeekTag(out tag) && tag.TagNumber == 4 && tag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong prio)) return false;
            priority = (BacnetPriority)prio;
        }

        request = new BacnetConfirmedServiceRequest.WriteProperty(objId, propId, val!.Value, arrayIndex, priority);
        return true;
    }
}
