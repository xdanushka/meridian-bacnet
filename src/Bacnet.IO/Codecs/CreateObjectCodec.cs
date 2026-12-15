using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet CreateObject requests (ASHRAE 135 Clause 15.8).
/// </summary>
public static class CreateObjectCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.CreateObject request)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;

        if (request.Specifier.IsType)
        {
            if (!writer.TryWriteContextEnumerated(0, (uint)request.Specifier.ObjectType)) return false;
        }
        else
        {
            if (!writer.TryWriteContextObjectId(1, request.Specifier.ObjectIdentifier)) return false;
        }

        if (!writer.TryWriteClosingTag(0)) return false;

        var initials = request.ListOfInitialValues.Span;
        if (initials.Length > 0)
        {
            if (!writer.TryWriteOpeningTag(1)) return false;
            for (int i = 0; i < initials.Length; i++)
            {
                if (!BacnetPropertyValueCodec.TryEncode(ref writer, initials[i])) return false;
            }
            if (!writer.TryWriteClosingTag(1)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.CreateObject? request)
    {
        request = null;

        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsOpeningTag) return false;

        if (!reader.TryReadTag(out tag) || !tag.IsContextSpecific) return false;

        BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier specifier;
        if (tag.TagNumber == 0 && !tag.IsOpeningTag && !tag.IsClosingTag)
        {
            if (!reader.TryReadEnumerated(tag.LengthValueType, out uint typeRaw)) return false;
            specifier = BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType((BacnetObjectType)typeRaw);
        }
        else if (tag.TagNumber == 1 && !tag.IsOpeningTag && !tag.IsClosingTag)
        {
            if (!reader.TryReadObjectId(out var objectId)) return false;
            specifier = BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromIdentifier(objectId);
        }
        else
        {
            return false;
        }

        if (!reader.TryReadTag(out tag) || !tag.IsClosingTagOf(0)) return false;

        BacnetPropertyValue[]? initials = null;
        if (reader.TryPeekTag(out tag) && tag.IsOpeningTag && tag.TagNumber == 1)
        {
            reader.TryReadTag(out _);
            var values = new List<BacnetPropertyValue>();
            while (reader.RemainingBytes > 0)
            {
                if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(1))
                {
                    reader.TryReadTag(out _);
                    break;
                }

                if (!BacnetPropertyValueCodec.TryDecode(ref reader, out var prop)) return false;
                values.Add(prop);
            }

            initials = values.ToArray();
        }

        request = new BacnetConfirmedServiceRequest.CreateObject(specifier, initials);
        return true;
    }
}
