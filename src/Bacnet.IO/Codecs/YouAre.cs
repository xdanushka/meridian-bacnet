using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet You-Are requests.
/// </summary>
public static class YouAre
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.YouAre request)
    {
        if (!writer.TryWriteUnsigned(request.VendorId)) return false;
        if (!writer.TryWriteCharacterString(request.ModelName)) return false;
        if (!writer.TryWriteCharacterString(request.SerialNumber)) return false;
        
        if (request.DeviceIdentifier.HasValue)
        {
            if (!writer.TryWriteObjectId(request.DeviceIdentifier.Value)) return false;
        }

        if (request.DeviceMacAddress.HasValue)
        {
            if (!writer.TryWriteOctetString(request.DeviceMacAddress.Value.Span)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.YouAre? request)
    {
        request = null;

        // Vendor ID
        if (!reader.TryReadTag(out var t1) || !t1.IsApplication || t1.TagNumber != (byte)BacnetApplicationTags.UnsignedInt) return false;
        if (!reader.TryReadUnsigned(t1.LengthValueType, out var vendorId)) return false;

        // Model Name
        if (!reader.TryReadTag(out var t2) || !t2.IsApplication || t2.TagNumber != (byte)BacnetApplicationTags.CharacterString) return false;
        if (!reader.TryReadCharacterString(t2.LengthValueType, out var modelName)) return false;

        // Serial Number
        if (!reader.TryReadTag(out var t3) || !t3.IsApplication || t3.TagNumber != (byte)BacnetApplicationTags.CharacterString) return false;
        if (!reader.TryReadCharacterString(t3.LengthValueType, out var serialNum)) return false;

        BacnetObjectId? objectId = null;
        byte[]? macAddress = null;

        // Optional parameters loop
        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsApplication && tag.TagNumber == (byte)BacnetApplicationTags.ObjectId)
            {
                if (!reader.TryReadObjectId(out var oid)) return false;
                objectId = oid;
            }
            else if (tag.IsApplication && tag.TagNumber == (byte)BacnetApplicationTags.OctetString)
            {
                if (!reader.TryReadOctetString(tag.LengthValueType, out var mac)) return false;
                macAddress = mac;
            }
            else
            {
                // Unrecognized basic tag, skip the payload
                if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
            }
        }

        request = new BacnetUnconfirmedServiceRequest.YouAre(
            (ushort)vendorId, 
            modelName, 
            serialNum, 
            objectId, 
            macAddress);

        return true;
    }
}
