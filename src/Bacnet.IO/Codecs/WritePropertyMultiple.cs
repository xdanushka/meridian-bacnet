using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Write-Property-Multiple requests.
/// Defined in ASHRAE 135 Clause 15.11.
/// </summary>
public static class WritePropertyMultiple
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.WritePropertyMultiple request)
    {
        var specs = request.ListOfWriteAccessSpecifications.Span;
        for (int i = 0; i < specs.Length; i++)
        {
            if (!TryEncodeWriteAccessSpecification(ref writer, specs[i])) return false;
        }
        return true;
    }

    private static bool TryEncodeWriteAccessSpecification(ref BacnetWriter writer, WriteAccessSpecification spec)
    {
        // [0] objectIdentifier
        if (!writer.TryWriteContextObjectId(0, spec.ObjectIdentifier)) return false;

        // [1] listOfProperties (SEQUENCE OF BACnetPropertyValue)
        if (!writer.TryWriteOpeningTag(1)) return false;
        
        var props = spec.ListOfProperties.Span;
        for (int i = 0; i < props.Length; i++)
        {
            if (!BacnetPropertyValueCodec.TryEncode(ref writer, props[i])) return false;
        }

        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.WritePropertyMultiple? request)
    {
        request = null;
        var specs = new List<WriteAccessSpecification>();

        while (reader.RemainingBytes > 0)
        {
            if (!TryDecodeWriteAccessSpecification(ref reader, out var spec)) return false;
            specs.Add(spec);
        }

        request = new BacnetConfirmedServiceRequest.WritePropertyMultiple(specs.ToArray());
        return true;
    }

    private static bool TryDecodeWriteAccessSpecification(ref BacnetReader reader, out WriteAccessSpecification spec)
    {
        spec = default;
        BacnetObjectId objId = default;

        // [0] objectIdentifier
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out objId)) return false;

        // [1] listOfProperties
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 1 || !tag.IsOpeningTag) return false;

        var props = new List<BacnetPropertyValue>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(1))
            {
                reader.TryReadTag(out _);
                break;
            }

            if (!BacnetPropertyValueCodec.TryDecode(ref reader, out var prop)) return false;
            props.Add(prop);
        }

        spec = new WriteAccessSpecification(objId, props.ToArray());
        return true;
    }
}
