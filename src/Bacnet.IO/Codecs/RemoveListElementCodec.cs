using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet RemoveListElement requests (ASHRAE 135 Clause 15.7).
/// </summary>
public static class RemoveListElementCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.RemoveListElement request)
    {
        return ListElementRequestCodec.TryEncode(
            ref writer,
            request.ObjectIdentifier,
            request.PropertyIdentifier,
            request.PropertyArrayIndex,
            request.ListOfElements);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.RemoveListElement? request)
    {
        request = null;
        if (!ListElementRequestCodec.TryDecode(
                ref reader,
                out var objectId,
                out var propertyId,
                out var arrayIndex,
                out var elements))
        {
            return false;
        }

        request = new BacnetConfirmedServiceRequest.RemoveListElement(objectId, propertyId, elements, arrayIndex);
        return true;
    }
}
