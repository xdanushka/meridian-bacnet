using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Who-Am-I requests.
/// </summary>
public static class WhoAmI
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.WhoAmI request)
    {
        if (!writer.TryWriteUnsigned(request.VendorId)) return false;
        if (!writer.TryWriteCharacterString(request.ModelName)) return false;
        if (!writer.TryWriteCharacterString(request.SerialNumber)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.WhoAmI? request)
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

        request = new BacnetUnconfirmedServiceRequest.WhoAmI((ushort)vendorId, modelName, serialNum);
        return true;
    }
}
