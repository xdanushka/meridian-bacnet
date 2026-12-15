using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet I-Am requests.
/// </summary>
public static class IAm
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.IAm request)
    {
        if (!writer.TryWriteObjectId(request.IAmDeviceIdentifier)) return false;
        if (!writer.TryWriteUnsigned(request.MaxApduLengthAccepted)) return false;
        if (!writer.TryWriteEnumerated((uint)request.SegmentationSupported)) return false;
        if (!writer.TryWriteUnsigned(request.VendorId)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.IAm? request)
    {
        request = null;

        // Reading Device Object Identifier
        if (!reader.TryReadTag(out var tag1) || !tag1.IsApplication || tag1.TagNumber != (byte)BacnetApplicationTags.ObjectId) return false;
        if (!reader.TryReadObjectId(out var deviceId)) return false;

        // Reading Max APDU Length
        if (!reader.TryReadTag(out var tag2) || !tag2.IsApplication || tag2.TagNumber != (byte)BacnetApplicationTags.UnsignedInt) return false;
        if (!reader.TryReadUnsigned(tag2.LengthValueType, out var maxApduLen)) return false;

        // Reading Segmentation Supported
        if (!reader.TryReadTag(out var tag3) || !tag3.IsApplication || tag3.TagNumber != (byte)BacnetApplicationTags.Enumerated) return false;
        if (!reader.TryReadEnumerated(tag3.LengthValueType, out var segmentationVal)) return false;

        // Reading Vendor ID
        if (!reader.TryReadTag(out var tag4) || !tag4.IsApplication || tag4.TagNumber != (byte)BacnetApplicationTags.UnsignedInt) return false;
        if (!reader.TryReadUnsigned(tag4.LengthValueType, out var vendorId)) return false;

        request = new BacnetUnconfirmedServiceRequest.IAm(
            deviceId,
            (uint)maxApduLen,
            (BacnetSegmentation)segmentationVal,
            (ushort)vendorId);

        return true;
    }
}
