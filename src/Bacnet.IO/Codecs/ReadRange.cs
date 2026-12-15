using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Range requests.
/// </summary>
public static class ReadRange
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.ReadRange request)
    {
        if (!writer.TryWriteContextObjectId(0, request.ObjectIdentifier)) return false;
        if (!writer.TryWriteContextEnumerated(1, (uint)request.PropertyIdentifier)) return false;
        
        if (request.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, request.PropertyArrayIndex.Value)) return false;
        }

        if (request.RangeType.HasValue)
        {
            byte tagNumber = (byte)request.RangeType.Value;
            if (!writer.TryWriteOpeningTag(tagNumber)) return false;

            if (request.RangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByPosition)
            {
                if (!request.ReferenceUnsigned.HasValue || !request.Count.HasValue) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromUnsigned(request.ReferenceUnsigned.Value))) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromSigned(request.Count.Value))) return false;
            }
            else if (request.RangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.BySequenceNumber)
            {
                if (!request.ReferenceUnsigned.HasValue || !request.Count.HasValue) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromUnsigned(request.ReferenceUnsigned.Value))) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromSigned(request.Count.Value))) return false;
            }
            else if (request.RangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByTime)
            {
                if (!request.ReferenceTime.HasValue || !request.Count.HasValue) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, new BacnetValue(BacnetApplicationTags.Date, request.ReferenceTime.Value.Date))) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, new BacnetValue(BacnetApplicationTags.Time, request.ReferenceTime.Value.Time))) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromSigned(request.Count.Value))) return false;
            }

            if (!writer.TryWriteClosingTag(tagNumber)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.ReadRange? request)
    {
        request = null;
        BacnetObjectId objId = default;
        uint propId = 0;
        uint? arrayIndex = null;
        BacnetConfirmedServiceRequest.ReadRange.RangeChoice? rangeType = null;
        uint? refUnsigned = null;
        BacnetDateTime? refTime = null;
        short? count = null;

        bool hasObjId = false;
        bool hasPropId = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var tag)) break;

            if (tag.IsContextSpecific)
            {
                if (tag.TagNumber == 0)
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadObjectId(out objId)) return false;
                    hasObjId = true;
                }
                else if (tag.TagNumber == 1)
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadEnumerated(tag.LengthValueType, out propId)) return false;
                    hasPropId = true;
                }
                else if (tag.TagNumber == 2)
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
                    arrayIndex = (uint)idx;
                }
                else if (tag.IsOpeningTag && (tag.TagNumber == 3 || tag.TagNumber == 6 || tag.TagNumber == 7))
                {
                    reader.TryReadTag(out _);
                    rangeType = (BacnetConfirmedServiceRequest.ReadRange.RangeChoice)tag.TagNumber;

                    if (rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByPosition ||
                        rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.BySequenceNumber)
                    {
                        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val1) || val1.Tag != BacnetApplicationTags.UnsignedInt) return false;
                        refUnsigned = (uint)(val1.RawValue ?? 0u);

                        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val2) || val2.Tag != BacnetApplicationTags.SignedInt) return false;
                        count = (short)(int)(val2.RawValue ?? 0);
                    }
                    else if (rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByTime)
                    {
                        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val1) || val1.Tag != BacnetApplicationTags.Date) return false;
                        var date = (BacnetDate)val1.RawValue!;

                        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val2) || val2.Tag != BacnetApplicationTags.Time) return false;
                        var time = (BacnetTime)val2.RawValue!;

                        refTime = new BacnetDateTime(date, time);

                        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val3) || val3.Tag != BacnetApplicationTags.SignedInt) return false;
                        count = (short)(int)(val3.RawValue ?? 0);
                    }

                    if (!reader.TryReadTag(out var closeTag) || !closeTag.IsClosingTagOf((byte)rangeType)) return false;
                }
                else
                {
                    reader.TryReadTag(out _);
                    if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                }
            }
            else
            {
                break;
            }
        }

        if (hasObjId && hasPropId)
        {
            if (rangeType == null)
                request = BacnetConfirmedServiceRequest.ReadRange.CreateAllRecords(objId, (BacnetPropertyIdentifier)propId, arrayIndex);
            else if (rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByPosition)
                request = BacnetConfirmedServiceRequest.ReadRange.CreateByPosition(objId, (BacnetPropertyIdentifier)propId, refUnsigned!.Value, count!.Value, arrayIndex);
            else if (rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.BySequenceNumber)
                request = BacnetConfirmedServiceRequest.ReadRange.CreateBySequenceNumber(objId, (BacnetPropertyIdentifier)propId, refUnsigned!.Value, count!.Value, arrayIndex);
            else if (rangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByTime)
                request = BacnetConfirmedServiceRequest.ReadRange.CreateByTime(objId, (BacnetPropertyIdentifier)propId, refTime!.Value, count!.Value, arrayIndex);

            return request != null;
        }

        return false;
    }
}
