using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet DeleteObject requests (ASHRAE 135 Clause 15.9):
/// an application-tagged BACnetObjectIdentifier.
/// </summary>
public static class DeleteObjectCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.DeleteObject request)
    {
        return writer.TryWriteObjectId(request.ObjectIdentifier);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.DeleteObject? request)
    {
        request = null;

        if (!reader.TryReadTag(out var tag) || !tag.IsApplication || tag.TagNumber != (byte)BacnetApplicationTags.ObjectId)
            return false;
        if (!reader.TryReadObjectId(out var objectId))
            return false;

        request = new BacnetConfirmedServiceRequest.DeleteObject(objectId);
        return true;
    }
}
