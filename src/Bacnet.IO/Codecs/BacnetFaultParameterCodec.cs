using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.IO;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetFaultParameter CHOICE values.
/// Defined in ASHRAE 135-2020.
/// </summary>
public static class BacnetFaultParameterCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific) return false;

        var choice = (BacnetFaultType)tag.TagNumber;

        // Choice 0 (None) is a primitive NULL tag
        if (choice == BacnetFaultType.None)
        {
            reader.TryReadTag(out _);
            parameter = BacnetFaultParameter.NoneFault.Instance;
            return true;
        }

        if (!tag.IsOpeningTag) return false;
        reader.TryReadTag(out _); // consume opening tag

        bool success = choice switch
        {
            BacnetFaultType.FaultCharacterstring => TryDecodeFaultCharacterstring(ref reader, out parameter),
            BacnetFaultType.FaultExtended => false, // Skipped
            BacnetFaultType.FaultLifeSafety => TryDecodeFaultLifeSafety(ref reader, out parameter),
            BacnetFaultType.FaultState => TryDecodeFaultState(ref reader, out parameter),
            BacnetFaultType.FaultStatusFlags => TryDecodeFaultStatusFlags(ref reader, out parameter),
            BacnetFaultType.FaultOutOfRange => TryDecodeFaultOutOfRange(ref reader, out parameter),
            BacnetFaultType.FaultListed => TryDecodeFaultListed(ref reader, out parameter),
            _ => false
        };

        if (success)
        {
            if (!reader.TryReadClosingTag(tag.TagNumber)) return false;
        }

        return success;
    }

    private static bool TryDecodeFaultCharacterstring(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadOpeningTag(0)) return false;
        var values = new List<string>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t) && t.IsClosingTagOf(0)) break;
            if (!reader.TryReadCharacterString(out var s)) return false;
            values.Add(s);
        }
        if (!reader.TryReadClosingTag(0)) return false;
        parameter = new BacnetFaultParameter.FaultCharacterstring(values.ToArray());
        return true;
    }

    private static bool TryDecodeFaultLifeSafety(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadOpeningTag(0)) return false;
        var values = new List<BacnetLifeSafetyState>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t) && t.IsClosingTagOf(0)) break;
            if (!reader.TryReadEnumerated(out var e)) return false;
            values.Add((BacnetLifeSafetyState)e);
        }
        if (!reader.TryReadClosingTag(0)) return false;

        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 1, out var mode)) return false;

        parameter = new BacnetFaultParameter.FaultLifeSafety(values.ToArray(), mode);
        return true;
    }

    private static bool TryDecodeFaultState(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadOpeningTag(0)) return false;
        var values = new List<BacnetPropertyStates>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var tag) && tag.IsClosingTagOf(0)) break;
            if (BacnetPropertyStatesCodec.TryDecode(ref reader, out var state)) values.Add(state);
            else break;
        }
        if (!reader.TryReadClosingTag(0)) return false;

        parameter = new BacnetFaultParameter.FaultState(values.ToArray());
        return true;
    }

    private static bool TryDecodeFaultStatusFlags(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 0, out var reference)) return false;
        parameter = new BacnetFaultParameter.FaultStatusFlags(reference);
        return true;
    }

    private static bool TryDecodeFaultOutOfRange(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!TryDecodeRangeLimit(ref reader, 0, out var min)) return false;
        if (!TryDecodeRangeLimit(ref reader, 1, out var max)) return false;
        parameter = new BacnetFaultParameter.FaultOutOfRange(min, max);
        return true;
    }

    private static bool TryDecodeRangeLimit(ref BacnetReader reader, byte contextTag, out BacnetFaultParameter.RangeLimit limit)
    {
        limit = default;
        if (!reader.TryReadOpeningTag(contextTag)) return false;
        if (!reader.TryPeekTag(out var tag)) return false;

        object? val = null;
        bool result = tag.TagNumber switch
        {
            0 => reader.TryReadContextReal(0, out float r) ? (val = r) != null : false,
            1 => reader.TryReadContextUnsigned(1, out ulong u) ? (val = u) != null : false,
            2 => reader.TryReadContextDouble(2, out double d) ? (val = d) != null : false,
            3 => reader.TryReadContextSigned(3, out long i) ? (val = i) != null : false,
            _ => false
        };

        if (result)
        {
            limit = new BacnetFaultParameter.RangeLimit(val!);
            if (!reader.TryReadClosingTag(contextTag)) return false;
            return true;
        }
        return false;
    }

    private static bool TryDecodeFaultListed(ref BacnetReader reader, out BacnetFaultParameter parameter)
    {
        parameter = null!;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 0, out var reference)) return false;
        parameter = new BacnetFaultParameter.FaultListed(reference);
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetFaultParameter parameter)
    {
        if (parameter == null) return false;

        byte choiceTag = (byte)parameter.Choice;

        if (parameter.Choice == BacnetFaultType.None)
            return writer.TryWriteContextTag(choiceTag, 0);

        if (!writer.TryWriteOpeningTag(choiceTag)) return false;

        bool success = parameter switch
        {
            BacnetFaultParameter.FaultCharacterstring fcs => TryEncodeFaultCharacterstring(ref writer, fcs),
            BacnetFaultParameter.FaultLifeSafety fls => TryEncodeFaultLifeSafety(ref writer, fls),
            BacnetFaultParameter.FaultState fs => TryEncodeFaultState(ref writer, fs),
            BacnetFaultParameter.FaultStatusFlags fsf => TryEncodeFaultStatusFlags(ref writer, fsf),
            BacnetFaultParameter.FaultOutOfRange foor => TryEncodeFaultOutOfRange(ref writer, foor),
            BacnetFaultParameter.FaultListed listed => TryEncodeFaultListed(ref writer, listed),
            _ => false
        };

        if (!success) return false;
        return writer.TryWriteClosingTag(choiceTag);
    }

    private static bool TryEncodeFaultCharacterstring(ref BacnetWriter writer, BacnetFaultParameter.FaultCharacterstring parameter)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var value in parameter.ListOfFaultValues.ToArray())
        {
            if (!writer.TryWriteCharacterString(value)) return false;
        }
        return writer.TryWriteClosingTag(0);
    }

    private static bool TryEncodeFaultLifeSafety(ref BacnetWriter writer, BacnetFaultParameter.FaultLifeSafety parameter)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var value in parameter.ListOfFaultValues.ToArray())
        {
            if (!writer.TryWriteEnumerated((uint)value)) return false;
        }
        if (!writer.TryWriteClosingTag(0)) return false;
        return BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 1, parameter.ModePropertyReference);
    }

    private static bool TryEncodeFaultState(ref BacnetWriter writer, BacnetFaultParameter.FaultState parameter)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var state in parameter.ListOfFaultValues.ToArray())
        {
            if (!BacnetPropertyStatesCodec.TryEncode(ref writer, state)) return false;
        }
        return writer.TryWriteClosingTag(0);
    }

    private static bool TryEncodeFaultStatusFlags(ref BacnetWriter writer, BacnetFaultParameter.FaultStatusFlags parameter) =>
        BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 0, parameter.StatusFlagsReference);

    private static bool TryEncodeFaultOutOfRange(ref BacnetWriter writer, BacnetFaultParameter.FaultOutOfRange parameter)
    {
        if (!TryEncodeRangeLimit(ref writer, 0, parameter.MinNormalValue)) return false;
        return TryEncodeRangeLimit(ref writer, 1, parameter.MaxNormalValue);
    }

    private static bool TryEncodeFaultListed(ref BacnetWriter writer, BacnetFaultParameter.FaultListed parameter) =>
        BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 0, parameter.FaultListReference);

    private static bool TryEncodeRangeLimit(ref BacnetWriter writer, byte contextTag, BacnetFaultParameter.RangeLimit limit)
    {
        if (!writer.TryWriteOpeningTag(contextTag)) return false;

        bool encoded = limit.Value switch
        {
            float f => writer.TryWriteContextReal(0, f),
            double d => writer.TryWriteContextDouble(2, d),
            uint u => writer.TryWriteContextUnsigned(1, u),
            ulong u => writer.TryWriteContextUnsigned(1, u),
            int i => writer.TryWriteContextSigned(3, i),
            long l => writer.TryWriteContextSigned(3, l),
            _ => false
        };

        if (!encoded) return false;
        return writer.TryWriteClosingTag(contextTag);
    }
}
