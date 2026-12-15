using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet AddListElement requests (ASHRAE 135 Clause 15.6).
/// </summary>
public static class AddListElementCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.AddListElement request)
    {
        return ListElementRequestCodec.TryEncode(
            ref writer,
            request.ObjectIdentifier,
            request.PropertyIdentifier,
            request.PropertyArrayIndex,
            request.ListOfElements);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.AddListElement? request)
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

        request = new BacnetConfirmedServiceRequest.AddListElement(objectId, propertyId, elements, arrayIndex);
        return true;
    }
}
