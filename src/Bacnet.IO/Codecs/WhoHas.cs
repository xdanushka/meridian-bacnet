using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Who-Has requests.
/// </summary>
public static class WhoHas
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.WhoHas request)
    {
        if (request.DeviceInstanceRangeLimits.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(0, request.DeviceInstanceRangeLimits.Value.Low)) return false;
            if (!writer.TryWriteContextUnsigned(1, request.DeviceInstanceRangeLimits.Value.High)) return false;
        }

        if (request.Object.IsIdentifier)
        {
            if (!writer.TryWriteContextObjectId(2, request.Object.Identifier)) return false;
        }
        else
        {
            if (string.IsNullOrEmpty(request.Object.Name)) return false;
            if (!writer.TryWriteContextCharacterString(3, request.Object.Name)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.WhoHas? request)
    {
        request = null;
        uint? low = null;
        uint? high = null;
        BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice? objectChoice = null;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsContextSpecific)
            {
                switch (tag.TagNumber)
                {
                    case 0:
                        if (!reader.TryReadUnsigned(tag.LengthValueType, out var l)) return false;
                        low = (uint)l;
                        break;
                    case 1:
                        if (!reader.TryReadUnsigned(tag.LengthValueType, out var h)) return false;
                        high = (uint)h;
                        break;
                    case 2:
                        if (!reader.TryReadObjectId(out var oid)) return false;
                        objectChoice = BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromIdentifier(oid);
                        break;
                    case 3:
                        if (!reader.TryReadCharacterString(tag.LengthValueType, out var name)) return false;
                        objectChoice = BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromName(name);
                        break;
                    default:
                        if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                        break;
                }
            }
        }

        if (objectChoice.HasValue)
        {
            BacnetUnconfirmedServiceRequest.WhoHas.Limits? limits = null;
            if (low.HasValue && high.HasValue)
            {
                limits = new BacnetUnconfirmedServiceRequest.WhoHas.Limits(low.Value, high.Value);
            }
            request = new BacnetUnconfirmedServiceRequest.WhoHas(objectChoice.Value, limits);
            return true;
        }

        return false;
    }
}
