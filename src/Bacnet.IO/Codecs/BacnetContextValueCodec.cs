using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Dispatches context-tagged value decoding based on the BACnet Property Identifier.
/// <para>
/// Many BACnet properties use constructed (context-tagged) types that cannot be decoded
/// by <see cref="BacnetValueCodec"/> (which handles application-tagged primitives only).
/// This codec maintains a property-to-decoder mapping and routes decoding to the
/// appropriate handler.
/// </para>
/// </summary>
/// <remarks>
/// To add a new complex type:
/// 1. Create a dedicated codec (e.g., <c>BacnetFooCodec</c>) with a static TryDecode method.
/// 2. Register the mapping in <see cref="PropertyDecoders"/>.
/// </remarks>
public static class BacnetContextValueCodec
{
    private delegate bool CodecDecoder<T>(ref BacnetReader reader, out T result);

    /// <summary>
    /// Delegate for decoding a context-tagged value from the reader.
    /// Returns a <see cref="BacnetValue"/> wrapping the decoded object, or null on failure.
    /// </summary>
    public delegate BacnetValue? ContextDecoder(ref BacnetReader reader);

    /// <summary>
    /// Maps Property Identifiers to their context-value decoders.
    /// </summary>
    private static readonly Dictionary<BacnetPropertyIdentifier, ContextDecoder> PropertyDecoders = new()
    {
        // BACnetTimeStamp properties
        [BacnetPropertyIdentifier.EventTimeStamps] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.LastRestoreTime] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.TimeOfDeviceRestart] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.LastCommandTime] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.LastAccessEvent] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.AccessEventTime] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.LastUseTime] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.TimeOfStrikeCountReset] = DecodeTimeStamp,
        [BacnetPropertyIdentifier.LastStateChange] = DecodeTimeStamp,

        // BACnetDateTime properties
        [BacnetPropertyIdentifier.ChangeOfStateTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.UpdateTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.StartTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.StopTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.ModificationDate] = DecodeDateTime,
        [BacnetPropertyIdentifier.ValueChangeTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.ExpirationTime] = DecodeDateTime,
        [BacnetPropertyIdentifier.ActivationTime] = DecodeDateTime,

        [BacnetPropertyIdentifier.DeviceAddressBinding] = DecodeAddressBinding,
        [BacnetPropertyIdentifier.ManualSlaveAddressBinding] = DecodeAddressBinding,
        [BacnetPropertyIdentifier.SlaveAddressBinding] = DecodeAddressBinding,
        [BacnetPropertyIdentifier.Action] = DecodeAction,
        [BacnetPropertyIdentifier.ActionText] = DecodeActionText,

        [BacnetPropertyIdentifier.LogDeviceObjectProperty] = DecodeDeviceObjectPropertyReference,
        [BacnetPropertyIdentifier.EventAlgorithmInhibitRef] = DecodeObjectPropertyReference,
        [BacnetPropertyIdentifier.ObjectPropertyReference] = DecodeObjectPropertyReference,
        [BacnetPropertyIdentifier.ListOfObjectPropertyReferences] = DecodeListOfObjectPropertyReferences,
        [BacnetPropertyIdentifier.DateList] = DecodeDateList,
        [BacnetPropertyIdentifier.RecipientList] = DecodeRecipientList,
        [BacnetPropertyIdentifier.EffectivePeriod] = DecodeDateRange,
        [BacnetPropertyIdentifier.WeeklySchedule] = DecodeWeeklySchedule,
        [BacnetPropertyIdentifier.ExceptionSchedule] = DecodeExceptionSchedule,
        [BacnetPropertyIdentifier.EventParameters] = DecodeEventParameter,
        [BacnetPropertyIdentifier.FaultParameters] = DecodeFaultParameter,
        [BacnetPropertyIdentifier.DateList] = DecodeDateList,

        // Future: Add more complex type mappings here
        // [BacnetPropertyIdentifier.Foo] = DecodeFoo,
        [BacnetPropertyIdentifier.Tags] = DecodeTags,
        [BacnetPropertyIdentifier.Scale] = DecodeScale,
        [BacnetPropertyIdentifier.Prescale] = DecodePrescale,
        [BacnetPropertyIdentifier.LoggingRecord] = DecodeAccumulatorRecord,
    };

    /// <summary>
    /// Attempts to decode a context-tagged value using the property-specific decoder.
    /// </summary>
    /// <param name="reader">The reader positioned at the context tag.</param>
    /// <param name="propertyId">The property identifier to look up the decoder for.</param>
    /// <param name="value">The decoded value, or null if no decoder matched or decoding failed.</param>
    /// <returns>True if a decoder was found and succeeded; false otherwise.</returns>
    public static bool TryDecode(ref BacnetReader reader, BacnetPropertyIdentifier propertyId, out BacnetValue? value)
    {
        value = null;

        if (PropertyDecoders.TryGetValue(propertyId, out var decoder))
        {
            value = decoder(ref reader);
            return value.HasValue;
        }

        return false;
    }

    /// <summary>
    /// Checks whether a property has a registered context-value decoder.
    /// </summary>
    public static bool HasDecoder(BacnetPropertyIdentifier propertyId)
        => PropertyDecoders.ContainsKey(propertyId);

    // -----------------------------------------------------------------------
    // Decoder implementations using DecodeRobust to handle wrapped/flat sequences
    // -----------------------------------------------------------------------

    private static BacnetValue? DecodeTimeStamp(ref BacnetReader reader)
    {
        if (BacnetTimeStampCodec.TryDecode(ref reader, out var ts))
            return new BacnetValue(BacnetApplicationTags.DateTime, ts);
        return null;
    }

    private static BacnetValue? DecodeDateTime(ref BacnetReader reader)
    {
        if (BacnetDateTimeCodec.TryDecode(ref reader, out var dt))
            return new BacnetValue(BacnetApplicationTags.DateTime, dt);
        return null;
    }

    private static BacnetValue? DecodeScale(ref BacnetReader reader)
        => DecodeRobust<BacnetScale>(ref reader, BacnetScaleCodec.TryDecode);

    private static BacnetValue? DecodePrescale(ref BacnetReader reader)
        => DecodeRobust<BacnetPrescale>(ref reader, BacnetPrescaleCodec.TryDecode);

    private static BacnetValue? DecodeAccumulatorRecord(ref BacnetReader reader)
        => DecodeRobust<BacnetAccumulatorRecord>(ref reader, BacnetAccumulatorRecordCodec.TryDecode);

    private static BacnetValue? DecodeDeviceObjectPropertyReference(ref BacnetReader reader)
        => DecodeRobust<BacnetDeviceObjectPropertyReference>(ref reader, BacnetDeviceObjectPropertyReferenceCodec.TryDecode);

    private static BacnetValue? DecodeObjectPropertyReference(ref BacnetReader reader)
        => DecodeRobust<BacnetObjectPropertyReference>(ref reader, BacnetObjectPropertyReferenceCodec.TryDecode);

    private static BacnetValue? DecodeCalendarEntry(ref BacnetReader reader)
        => DecodeRobust<BacnetCalendarEntry>(ref reader, BacnetCalendarEntryCodec.TryDecode);

    private static BacnetValue? DecodeDateRange(ref BacnetReader reader)
        => DecodeRobust<BacnetDateRange>(ref reader, BacnetDateRangeCodec.TryDecode);

    private static BacnetValue? DecodeDailySchedule(ref BacnetReader reader)
        => DecodeRobust<BacnetDailySchedule>(ref reader, BacnetDailyScheduleCodec.TryDecode);

    private static BacnetValue? DecodeSpecialEvent(ref BacnetReader reader)
        => DecodeRobust<BacnetSpecialEvent>(ref reader, BacnetSpecialEventCodec.TryDecode);

    private static BacnetValue? DecodeEventParameter(ref BacnetReader reader)
        => DecodeRobust<BacnetEventParameter>(ref reader, BacnetEventParameterCodec.TryDecode);

    private static BacnetValue? DecodeFaultParameter(ref BacnetReader reader)
        => DecodeRobust<BacnetFaultParameter>(ref reader, BacnetFaultParameterCodec.TryDecode);

    private static BacnetValue? DecodeAddressBinding(ref BacnetReader reader)
    {
        var bindings = new List<BacnetAddressBinding>();
        var backup = reader;

        // 1. Try decoding as standard flat sequence of elements
        while (reader.RemainingBytes > 0)
        {
            if (!BacnetAddressBindingCodec.TryDecode(ref reader, out var binding))
            {
                break;
            }
            bindings.Add(binding);
        }

        // 2. Backward compatibility fallback for index-wrapped elements [0] ... [1] ...
        if (bindings.Count == 0)
        {
            reader = backup;
            byte idx = 0;
            while (reader.RemainingBytes > 0)
            {
                if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag && tag.TagNumber == idx)
                {
                    reader.TryReadTag(out _); // consume opening tag
                    
                    // We need to temporarily decode using a context-tagged decoder if legacy devices used it,
                    // but since BacnetAddressBindingCodec.TryDecode is now flat, we check if it was context-tagged [0] inside it.
                    // To handle this, we can try robust decoding.
                    if (reader.TryPeekTag(out var innerTag) && innerTag.IsContextSpecific && innerTag.TagNumber == 0)
                    {
                        // It has context tag [0] inside
                        if (!reader.TryReadTag(out _) || !reader.TryReadObjectId(out var deviceId)) break;
                        if (!reader.TryReadTag(out var addrOpeningTag) || !addrOpeningTag.IsOpeningTag || addrOpeningTag.TagNumber != 1) break;
                        if (!BacnetAddressCodec.TryDecode(ref reader, out var address)) break;
                        if (!reader.TryReadTag(out var addrClosingTag) || !addrClosingTag.IsClosingTagOf(1)) break;
                        
                        bindings.Add(new BacnetAddressBinding(deviceId, address));
                    }
                    else
                    {
                        // Flat sequence inside index-wrapper
                        if (!BacnetAddressBindingCodec.TryDecode(ref reader, out var binding))
                        {
                            break;
                        }
                        bindings.Add(binding);
                    }

                    if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(idx))
                    {
                        break;
                    }
                    idx++;
                }
                else
                {
                    break;
                }
            }
        }

        if (bindings.Count == 0)
        {
            // Flat fallback 2 (flat primitives)
            reader = backup;
            while (reader.RemainingBytes > 0)
            {
                if (!BacnetAddressBindingCodec.TryDecodeFlat(ref reader, out var binding))
                {
                    break;
                }
                bindings.Add(binding);
            }
        }

        if (bindings.Count == 0)
        {
            // Try single wrapped element (without index, or just check tag.IsOpeningTag)
            reader = backup;
            if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag)
            {
                reader.TryReadTag(out _); // consume opening tag
                if (BacnetAddressBindingCodec.TryDecode(ref reader, out var binding))
                {
                    if (reader.TryReadTag(out var closing) && closing.IsClosingTagOf(tag.TagNumber))
                    {
                        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { binding });
                    }
                }
            }

            reader = backup;
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetAddressBinding>());
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, bindings.ToArray());
    }

    private static BacnetValue? DecodeAction(ref BacnetReader reader)
    {
        var actionLists = new List<BacnetActionList>();
        var backup = reader;
        byte idx = 0;
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag && tag.TagNumber == idx)
            {
                reader.TryReadTag(out _); // consume opening tag
                if (!BacnetActionListCodec.TryDecode(ref reader, out var actionList))
                {
                    reader = backup;
                    return null;
                }
                actionLists.Add(actionList);
                if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(idx))
                {
                    reader = backup;
                    return null;
                }
                idx++;
            }
            else
            {
                break;
            }
        }
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, actionLists.ToArray());
    }

    private static BacnetValue? DecodeActionText(ref BacnetReader reader)
    {
        var list = new List<string>();
        var backup = reader;
        byte idx = 0;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var tag)) break;

            if (tag.IsOpeningTag && tag.TagNumber == idx)
            {
                reader.TryReadTag(out _);
                if (!reader.TryReadTag(out var innerTag) || innerTag.TagNumber != (uint)BacnetApplicationTags.CharacterString || innerTag.Class != BacnetTagClass.Application)
                {
                    reader = backup;
                    return null;
                }
                if (!reader.TryReadCharacterString(innerTag.LengthValueType, out var str))
                {
                    reader = backup;
                    return null;
                }
                if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(idx))
                {
                    reader = backup;
                    return null;
                }
                list.Add(str);
                idx++;
            }
            else if (tag.Class == BacnetTagClass.Application && tag.TagNumber == (uint)BacnetApplicationTags.CharacterString)
            {
                reader.TryReadTag(out _);
                if (!reader.TryReadCharacterString(tag.LengthValueType, out var str))
                {
                    reader = backup;
                    return null;
                }
                list.Add(str);
            }
            else
            {
                break;
            }
        }
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.ToArray());
    }

    /// <summary>
    /// Robustly attempts to decode a complex type by trying both 'flat' and 'wrapped' formats.
    /// This handles variations in how different devices encode array elements and sequences.
    /// </summary>
    private static BacnetValue? DecodeRobust<T>(ref BacnetReader reader, CodecDecoder<T> decoder)
    {
        var backup = reader;

        // 1. Try direct decoding (handles flat sequences or when the current tag IS the first tag of the type)
        if (decoder(ref reader, out var result))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, result!);

        // 2. Rollback and try as a wrapped element: [Opening Tag] ... sequence ... [Closing Tag]
        reader = backup;
        if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag && !tag.IsClosingTag)
        {
            reader.TryReadTag(out _); // consume suspected opening wrapper
            if (decoder(ref reader, out var wrappedResult))
            {
                if (reader.TryReadTag(out var closing) && closing.IsClosingTagOf(tag.TagNumber))
                    return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, wrappedResult!);
            }
        }

        reader = backup;
        return null;
    }

    private static BacnetValue? DecodeWeeklySchedule(ref BacnetReader reader)
    {
        var weekly = new BacnetDailySchedule[7];
        var backup = reader;

        // Flat form first: 7 consecutive BacnetDailySchedule sequences (each self-delimited
        // by its own [0] day-schedule tag). This is the spec-guaranteed shape for a
        // whole-array write and should be tried before any index-wrapper guess.
        bool flatOk = true;
        for (int i = 0; i < 7; i++)
        {
            if (!BacnetDailyScheduleCodec.TryDecode(ref reader, out var daily))
            {
                flatOk = false;
                break;
            }
            weekly[i] = daily;
        }
        if (flatOk)
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly);

        // Wrapped [0..6]
        reader = backup;
        if (TryDecodeWrappedWeeklySchedule(ref reader, weekly, zeroBased: true))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly);

        // Wrapped [1..7] (BACnet array indexing)
        reader = backup;
        if (TryDecodeWrappedWeeklySchedule(ref reader, weekly, zeroBased: false))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly);

        reader = backup;
        return null;
    }

    private static bool TryDecodeWrappedWeeklySchedule(ref BacnetReader reader, BacnetDailySchedule[] weekly, bool zeroBased)
    {
        for (int i = 0; i < 7; i++)
        {
            byte tag = zeroBased ? (byte)i : (byte)(i + 1);
            if (!reader.TryReadOpeningTag(tag))
                return false;
            if (!BacnetDailyScheduleCodec.TryDecode(ref reader, out var daily))
                return false;
            if (!reader.TryReadClosingTag(tag))
                return false;
            weekly[i] = daily;
        }

        return true;
    }


    private static BacnetValue? DecodeExceptionSchedule(ref BacnetReader reader)
    {
        var events = new List<BacnetSpecialEvent>();
        var backup = reader;

        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var peek) && peek.IsClosingTag)
                break;

            var elementBackup = reader;
            var elementValue = DecodeSpecialEvent(ref reader);

            if (elementValue is not { RawValue: BacnetSpecialEvent ev })
            {
                reader = elementBackup;
                break;
            }

            events.Add(ev);
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events.ToArray());
    }

    private static BacnetValue? DecodeListOfObjectPropertyReferences(ref BacnetReader reader)
    {
        var refs = new List<BacnetDeviceObjectPropertyReference>();
        var backup = reader;

        // Preferred: flat LIST OF BACnetDeviceObjectPropertyReference (Meridian encode path).
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var peek) && peek.IsClosingTag)
                break;

            var elementBackup = reader;
            var elementValue = DecodeDeviceObjectPropertyReference(ref reader);

            if (elementValue is not { RawValue: BacnetDeviceObjectPropertyReference r })
            {
                reader = elementBackup;
                break;
            }

            refs.Add(r);
        }

        if (refs.Count > 0)
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refs.ToArray());

        // Backward compatibility: legacy index-wrapped elements [0]…[n].
        reader = backup;
        byte idx = 0;
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var peek) && peek.IsClosingTag)
                break;

            if (!reader.TryPeekTag(out var tag) || !tag.IsOpeningTag || tag.TagNumber != idx)
                break;

            reader.TryReadTag(out _);
            if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecode(ref reader, out var wrapped))
                break;

            if (!reader.TryReadClosingTag(idx))
                break;

            refs.Add(wrapped);
            idx++;
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refs.ToArray());
    }

    private static BacnetValue? DecodeDateList(ref BacnetReader reader)
    {
        var entries = new List<BacnetCalendarEntry>();
        var backup = reader;

        while (reader.RemainingBytes > 0)
        {
            // Stop before a closing tag that belongs to an outer wrapper (e.g. the
            // WriteProperty [3] property-value closing tag) rather than to another element.
            if (reader.TryPeekTag(out var peek) && peek.IsClosingTag)
                break;

            var elementBackup = reader;
            var elementValue = DecodeCalendarEntry(ref reader);

            if (elementValue is not { RawValue: BacnetCalendarEntry entry })
            {
                // Not a valid CalendarEntry at this position � stop rather than fail
                // the whole array. Anything already collected is still a valid
                // (possibly partial) BACnetLIST.
                reader = elementBackup;
                break;
            }

            entries.Add(entry);
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entries.ToArray());
    }

    private static BacnetValue? DecodeRecipientList(ref BacnetReader reader)
    {
        var entries = new List<BacnetDestination>();

        while (reader.RemainingBytes > 0)
        {
            // Check if we hit the end of the property-value wrapper
            if (reader.TryPeekTag(out var peek) && peek.IsClosingTag)
                break;

            var elementBackup = reader;

            // Swap out the decoding method here:
            if (!BacnetDestinationCodec.TryDecode(ref reader, out var dest))
            {
                reader = elementBackup;
                break;
            }

            entries.Add(dest);
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entries.ToArray());
    }

    private static BacnetValue? DecodeTags(ref BacnetReader reader)
    {
        var list = new List<BacnetNameValue>();
        var backup = reader;
        byte idx = 0;
        
        while (reader.RemainingBytes > 0)
        {
            // The Tags property is a BACnetARRAY, which can be encoded wrapped in context opening/closing tags indicating array indexes [0], [1], etc.
            if (reader.TryPeekTag(out var tag) && tag.IsOpeningTag && tag.TagNumber == idx)
            {
                if (!BacnetNameValueCodec.TryDecodeWrapped(ref reader, idx, out var val))
                {
                    reader = backup;
                    return null;
                }
                list.Add(val);
                idx++;
            }
            else
            {
                // Flat sequence decoding fallback
                if (!BacnetNameValueCodec.TryDecode(ref reader, out var val))
                {
                    break;
                }
                list.Add(val);
            }
        }
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.ToArray());
    }


}
