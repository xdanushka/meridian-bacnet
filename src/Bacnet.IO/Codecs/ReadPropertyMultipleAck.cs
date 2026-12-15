using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Property-Multiple Acknowledgments.
/// Defined in ASHRAE 135 Clause 15.7.
/// </summary>
public static class ReadPropertyMultipleAck
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceAck.ReadPropertyMultiple ack)
    {
        var results = ack.ListOfReadAccessResults.Span;
        for (int i = 0; i < results.Length; i++)
        {
            if (!TryEncodeReadAccessResult(ref writer, results[i])) return false;
        }
        return true;
    }

    private static bool TryEncodeReadAccessResult(ref BacnetWriter writer, ReadAccessResult result)
    {
        // [0] object-identifier
        if (!writer.TryWriteContextObjectId(0, result.ObjectIdentifier)) return false;

        // [1] list-of-results
        if (!writer.TryWriteOpeningTag(1)) return false;

        var propResults = result.Results.Span;
        for (int i = 0; i < propResults.Length; i++)
        {
            var res = propResults[i];
            
            // [2] property-identifier
            if (!writer.TryWriteContextEnumerated(2, (uint)res.PropertyIdentifier)) return false;
            
            // [3] property-array-index (OPTIONAL)
            if (res.PropertyArrayIndex.HasValue)
            {
                if (!writer.TryWriteContextUnsigned(3, res.PropertyArrayIndex.Value)) return false;
            }

            // read-result CHOICE
            if (res.ReadResult.Choice == BacnetReadResultChoice.PropertyValue)
            {
                // [4] property-value
                if (!writer.TryWriteOpeningTag(4)) return false;
                if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, res.ReadResult.PropertyValue)) return false;
                if (!writer.TryWriteClosingTag(4)) return false;
            }
            else
            {
                // [5] property-access-error
                // TODO: Implement more comprehensive error handling for specific error classes/codes
                if (!writer.TryWriteOpeningTag(5)) return false;
                if (!BacnetErrorCodec.TryEncode(ref writer, res.ReadResult.PropertyAccessError)) return false;
                if (!writer.TryWriteClosingTag(5)) return false;
            }
        }

        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceAck.ReadPropertyMultiple? ack)
    {
        ack = null;
        var results = new List<ReadAccessResult>();

        while (reader.RemainingBytes > 0)
        {
            if (!TryDecodeReadAccessResult(ref reader, out var result)) return false;
            results.Add(result);
        }

        ack = new BacnetConfirmedServiceAck.ReadPropertyMultiple(results.ToArray());
        return true;
    }

    private static bool TryDecodeReadAccessResult(ref BacnetReader reader, out ReadAccessResult result)
    {
        result = default!;
        BacnetObjectId objId = default;
        var propResults = new List<BacnetPropertyResult>();

        // [0] object-identifier
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out objId)) return false;

        // [1] list-of-results
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 1 || !tag.IsOpeningTag) return false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var peekTag)) return false;
            if (peekTag.IsClosingTagOf(1))
            {
                reader.TryReadTag(out _);
                break;
            }

            // [2] property-identifier
            if (!reader.TryReadTag(out var propTag) || propTag.TagNumber != 2 || !propTag.IsContextSpecific) return false;
            if (!reader.TryReadEnumerated(propTag.LengthValueType, out uint propId)) return false;

            // [3] property-array-index (OPTIONAL)
            uint? arrayIndex = null;
            if (reader.TryPeekTag(out var indexTag) && indexTag.TagNumber == 3 && indexTag.IsContextSpecific)
            {
                reader.TryReadTag(out _);
                if (!reader.TryReadUnsigned(indexTag.LengthValueType, out ulong idx)) return false;
                arrayIndex = (uint)idx;
            }

            // read-result CHOICE
            if (!reader.TryReadTag(out var choiceTag)) return false;
            
            BacnetReadResult readRes;
            var currentPropId = (BacnetPropertyIdentifier)propId;
            if (choiceTag.TagNumber == 4 && choiceTag.IsOpeningTag)
            {
                // [4] property-value — collect all elements
                var values = new System.Collections.Generic.List<BacnetValue>();
                int nesting = 0;

                while (reader.RemainingBytes > 0)
                {
                    if (!reader.TryPeekTag(out var innerTag)) return false;

                    if (innerTag.IsClosingTagOf(4) && nesting == 0)
                    {
                        reader.TryReadTag(out _); // Consume [/4]
                        break;
                    }

                    // At root level, try complex decoder first (even for application tags if a flat fallback exists)
                    if (nesting == 0 && !innerTag.IsClosingTag)
                    {
                        var ctxBackup = reader;
                        if (BacnetContextValueCodec.TryDecode(ref reader, currentPropId, out var ctxVal))
                        {
                            values.Add(ctxVal!.Value);
                        }
                        else if (innerTag.Class == BacnetTagClass.Application)
                        {
                            reader = ctxBackup;
                            if (BacnetValueCodec.TryReadApplicationValue(ref reader, out var appVal))
                                values.Add(appVal);
                            else return false;
                        }
                        else
                        {
                            // unknown context or failed decode — rollback and skip
                            reader = ctxBackup;
                            if (innerTag.IsOpeningTag)
                                SkipConstructedValue(ref reader);
                            else
                            {
                                reader.TryReadTag(out _);
                                reader.TryReadBytes((int)innerTag.LengthValueType, out _);
                            }
                            values.Add(BacnetValue.FromString("[Context]"));
                        }
                    }
                    else
                    {
                        if (innerTag.IsOpeningTag) nesting++;
                        else if (innerTag.IsClosingTag) nesting--;

                        reader.TryReadTag(out _);
                        if (!innerTag.IsOpeningTag && !innerTag.IsClosingTag)
                            reader.TryReadBytes((int)innerTag.LengthValueType, out _);
                    }
                }

                if (values.Count == 0)
                    readRes = new BacnetReadResult(BacnetValue.FromString("[Empty]"));
                else if (values.Count == 1)
                    readRes = new BacnetReadResult(values[0]);
                else
                    readRes = new BacnetReadResult(new BacnetValue(
                        BacnetApplicationTags.ContextSpecificEncoded, values.ToArray()));
            }
            else if (choiceTag.TagNumber == 5 && choiceTag.IsOpeningTag)
            {
                // [5] property-access-error
                if (!BacnetErrorCodec.TryDecode(ref reader, out var err)) return false;
                if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(5)) return false;
                readRes = new BacnetReadResult(err);
            }
            else
            {
                return false;
            }

            var propRef = arrayIndex.HasValue 
                ? new BacnetPropertyReference((BacnetPropertyIdentifier)propId, arrayIndex.Value)
                : new BacnetPropertyReference((BacnetPropertyIdentifier)propId);
            propResults.Add(new BacnetPropertyResult(propRef, readRes));
        }

        result = new ReadAccessResult(objId, propResults.ToArray());
        return true;
    }

    /// <summary>
    /// Skips an entire constructed (opening/closing tag) value by tracking nesting depth.
    /// The reader must be positioned at the opening tag.
    /// </summary>
    private static void SkipConstructedValue(ref BacnetReader reader)
    {
        if (!reader.TryReadTag(out var openTag) || !openTag.IsOpeningTag) return;
        byte contextNum = openTag.TagNumber;
        int depth = 1;

        while (reader.RemainingBytes > 0 && depth > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsOpeningTag) depth++;
            else if (tag.IsClosingTag) depth--;
            else if (!tag.IsOpeningTag && !tag.IsClosingTag)
            {
                // Skip the payload bytes of non-structural tags
                reader.TryReadBytes((int)tag.LengthValueType, out _);
            }
        }
    }
}
