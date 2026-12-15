using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Property-Multiple requests.
/// Defined in ASHRAE 135 Clause 15.7.
/// </summary>
public static class ReadPropertyMultiple
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.ReadPropertyMultiple request)
    {
        var specs = request.ListOfReadAccessSpecifications.Span;
        for (int i = 0; i < specs.Length; i++)
        {
            if (!TryEncodeSpecification(ref writer, specs[i])) return false;
        }
        return true;
    }

    private static bool TryEncodeSpecification(ref BacnetWriter writer, ReadAccessSpecification spec)
    {
        // [0] object-identifier
        if (!writer.TryWriteContextObjectId(0, spec.ObjectIdentifier)) return false;

        // [1] list-of-property-references
        if (!writer.TryWriteOpeningTag(1)) return false;
        
        var refs = spec.ListOfPropertyReferences.Span;
        for (int i = 0; i < refs.Length; i++)
        {
            // SEQUENCE { property-identifier [0], property-array-index [1] OPTIONAL }
            if (!writer.TryWriteContextEnumerated(0, (uint)refs[i].PropertyIdentifier)) return false;
            if (refs[i].PropertyArrayIndex.HasValue)
            {
                if (!writer.TryWriteContextUnsigned(1, refs[i].PropertyArrayIndex.Value)) return false;
            }
        }

        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.ReadPropertyMultiple? request)
    {
        request = null;
        var specs = new List<ReadAccessSpecification>();

        while (reader.RemainingBytes > 0)
        {
            if (!TryDecodeSpecification(ref reader, out var spec)) return false;
            specs.Add(spec);
        }

        request = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(specs.ToArray());
        return true;
    }

    private static bool TryDecodeSpecification(ref BacnetReader reader, out ReadAccessSpecification spec)
    {
        spec = default;
        BacnetObjectId objId = default;
        var propRefs = new List<BacnetPropertyReference>();

        // [0] object-identifier
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out objId)) return false;

        // [1] list-of-property-references
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 1 || !tag.IsOpeningTag) return false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var peekTag)) return false;
            if (peekTag.IsClosingTagOf(1))
            {
                reader.TryReadTag(out _); // Consume closing tag
                break;
            }

            // SEQUENCE { property-identifier [0], property-array-index [1] OPTIONAL }
            if (!reader.TryReadTag(out var propTag) || propTag.TagNumber != 0 || !propTag.IsContextSpecific) return false;
            if (!reader.TryReadEnumerated(propTag.LengthValueType, out uint propId)) return false;

            uint? arrayIndex = null;
            if (reader.TryPeekTag(out var indexTag) && indexTag.TagNumber == 1 && indexTag.IsContextSpecific && !indexTag.IsClosingTag)
            {
                reader.TryReadTag(out _);
                if (!reader.TryReadUnsigned(indexTag.LengthValueType, out ulong idx)) return false;
                arrayIndex = (uint)idx;
            }

            var propRef = arrayIndex.HasValue 
                ? new BacnetPropertyReference((BacnetPropertyIdentifier)propId, arrayIndex.Value)
                : new BacnetPropertyReference((BacnetPropertyIdentifier)propId);
            propRefs.Add(propRef);
        }

        spec = new ReadAccessSpecification(objId, propRefs.ToArray());
        return true;
    }
}
