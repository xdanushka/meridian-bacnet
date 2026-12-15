using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Property requests.
/// </summary>
public static class ReadProperty
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.ReadProperty request)
    {
        if (!writer.TryWriteContextObjectId(0, request.ObjectIdentifier)) return false;
        if (!writer.TryWriteContextEnumerated(1, (uint)request.PropertyIdentifier)) return false;
        
        if (request.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, request.PropertyArrayIndex.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.ReadProperty? request)
    {
        request = null;
        BacnetObjectId objId = default;
        uint propId = 0;
        uint? arrayIndex = null;

        bool hasObjId = false;
        bool hasPropId = false;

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
                    default:
                        if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                        break;
                }
            }
        }

        if (hasObjId && hasPropId)
        {
            request = new BacnetConfirmedServiceRequest.ReadProperty(objId, (BacnetPropertyIdentifier)propId, arrayIndex);
            return true;
        }

        return false;
    }
}
