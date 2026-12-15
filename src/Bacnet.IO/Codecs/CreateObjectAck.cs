using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet CreateObject-ACK (ASHRAE 135 Clause 15.8.2):
/// an application-tagged BACnetObjectIdentifier.
/// </summary>
public static class CreateObjectAck
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceAck.CreateObject ack)
    {
        return writer.TryWriteObjectId(ack.ObjectIdentifier);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceAck.CreateObject? ack)
    {
        ack = null;

        if (!reader.TryReadTag(out var tag) || !tag.IsApplication || tag.TagNumber != (byte)BacnetApplicationTags.ObjectId)
            return false;
        if (!reader.TryReadObjectId(out var objectId))
            return false;

        ack = new BacnetConfirmedServiceAck.CreateObject(objectId);
        return true;
    }
}
