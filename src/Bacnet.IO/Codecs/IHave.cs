using Bacnet.Core;
using Bacnet.Core.Services;
namespace Bacnet.IO.Codecs;
/// <summary>
/// Encoding and decoding of I-Have (Clause 16.9): deviceIdentifier, objectIdentifier and
/// objectName, all application-tagged.
/// </summary>
public static class IHave
{
    /// <summary>Encodes I-Have with application tags (Clause 21).</summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.IHave request)
    {
        if (!writer.TryWriteObjectId(request.DeviceIdentifier)) return false;
        if (!writer.TryWriteObjectId(request.ObjectIdentifier)) return false;
        if (!writer.TryWriteCharacterString(request.ObjectName)) return false;
        return true;
    }

    /// <summary>
    /// Decodes I-Have. Also accepts the context-tagged form written by Meridian 0.1 devices, so
    /// older simulators can still be found.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.IHave? request)
    {
        var start = reader;
        if (BacnetValueCodec.TryReadApplicationValue(ref reader, out var d) && d.RawValue is BacnetObjectId deviceId
            && BacnetValueCodec.TryReadApplicationValue(ref reader, out var o) && o.RawValue is BacnetObjectId objectId
            && BacnetValueCodec.TryReadApplicationValue(ref reader, out var n) && n.RawValue is string objectName)
        {
            request = new BacnetUnconfirmedServiceRequest.IHave(deviceId, objectId, objectName);
            return true;
        }
        reader = start;
        return TryDecodeContextTagged(ref reader, out request);
    }

    private static bool TryDecodeContextTagged(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.IHave? request)
    {
        request = null;
        BacnetObjectId deviceId = default;
        BacnetObjectId objectId = default;
        string objectName = string.Empty;
        bool hasDeviceId = false, hasObjectId = false, hasObjectName = false;
        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag) || !tag.IsContextSpecific) return false;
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
        if (hasDeviceId && hasObjectId && hasObjectName)
        {
            request = new BacnetUnconfirmedServiceRequest.IHave(deviceId, objectId, objectName);
            return true;
        }
        return false;
    }
}