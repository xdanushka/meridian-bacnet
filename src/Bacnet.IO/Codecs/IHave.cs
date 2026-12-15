using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet I-Have requests.
/// </summary>
public static class IHave
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.IHave request)
    {
        if (!writer.TryWriteContextObjectId(0, request.DeviceIdentifier)) return false;
        if (!writer.TryWriteContextObjectId(1, request.ObjectIdentifier)) return false;
        if (!writer.TryWriteContextCharacterString(2, request.ObjectName)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.IHave? request)
    {
        request = null;
        BacnetObjectId deviceId = default;
        BacnetObjectId objectId = default;
        string objectName = string.Empty;

        bool hasDeviceId = false;
        bool hasObjectId = false;
        bool hasObjectName = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsContextSpecific)
            {
                switch (tag.TagNumber)
                {
                    case 0:
                        if (!reader.TryReadObjectId(out deviceId)) return false;
                        hasDeviceId = true;
                        break;
                    case 1:
                        if (!reader.TryReadObjectId(out objectId)) return false;
                        hasObjectId = true;
                        break;
                    case 2:
                        if (!reader.TryReadCharacterString(tag.LengthValueType, out objectName)) return false;
                        hasObjectName = true;
                        break;
                    default:
                        if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                        break;
                }
            }
        }

        if (hasDeviceId && hasObjectId && hasObjectName)
        {
            request = new BacnetUnconfirmedServiceRequest.IHave(deviceId, objectId, objectName);
            return true;
        }

        return false;
    }
}
