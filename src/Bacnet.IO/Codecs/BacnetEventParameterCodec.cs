using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.IO;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetEventParameter CHOICE values.
/// Defined in ASHRAE 135-2020.
/// </summary>
public static class BacnetEventParameterCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific) return false;

        var choice = (BacnetEventParameterChoice)tag.TagNumber;

        // Choice 20 (None) is a primitive NULL tag, others are sequences
        if (choice == BacnetEventParameterChoice.None)
        {
            reader.TryReadTag(out _);
            parameter = BacnetEventParameter.NoneParameter.Instance;
            return true;
        }

        if (!tag.IsOpeningTag) return false;
        reader.TryReadTag(out _); // consume opening tag

        bool success = choice switch
        {
            BacnetEventParameterChoice.ChangeOfBitstring => TryDecodeChangeOfBitstring(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfState => TryDecodeChangeOfState(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfValue => TryDecodeChangeOfValue(ref reader, out parameter),
            BacnetEventParameterChoice.CommandFailure => TryDecodeCommandFailure(ref reader, out parameter),
            BacnetEventParameterChoice.FloatingLimit => TryDecodeFloatingLimit(ref reader, out parameter),
            BacnetEventParameterChoice.OutOfRange => TryDecodeOutOfRange(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfLifeSafety => TryDecodeChangeOfLifeSafety(ref reader, out parameter),
            BacnetEventParameterChoice.Extended => false, // Skipped as requested
            BacnetEventParameterChoice.BufferReady => TryDecodeBufferReady(ref reader, out parameter),
            BacnetEventParameterChoice.UnsignedRange => TryDecodeUnsignedRange(ref reader, out parameter),
            BacnetEventParameterChoice.AccessEvent => TryDecodeAccessEvent(ref reader, out parameter),
            BacnetEventParameterChoice.DoubleOutOfRange => TryDecodeDoubleOutOfRange(ref reader, out parameter),
            BacnetEventParameterChoice.SignedOutOfRange => TryDecodeSignedOutOfRange(ref reader, out parameter),
            BacnetEventParameterChoice.UnsignedOutOfRange => TryDecodeUnsignedOutOfRange(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfCharacterstring => TryDecodeChangeOfCharacterstring(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfStatusFlags => TryDecodeChangeOfStatusFlags(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfDiscreteValue => TryDecodeChangeOfDiscreteValue(ref reader, out parameter),
            BacnetEventParameterChoice.ChangeOfTimer => TryDecodeChangeOfTimer(ref reader, out parameter),
            _ => false
        };

        if (success)
        {
            if (!reader.TryReadClosingTag(tag.TagNumber)) return false;
        }
        
        return success;
    }

    private static bool TryDecodeChangeOfBitstring(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 1) return false;
        if (!reader.TryReadBytes((int)tag.LengthValueType, out var maskBytes)) return false;
        var mask = BacnetBitString.FromWireBytes(maskBytes[0], maskBytes.Slice(1));

        if (!reader.TryReadOpeningTag(2)) return false;
        var values = new System.Collections.Generic.List<BacnetBitString>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var inner) && inner.IsClosingTagOf(2)) break;
            if (!reader.TryReadTag(out var vTag)) return false;
            if (!reader.TryReadBytes((int)vTag.LengthValueType, out var vBytes)) return false;
            values.Add(BacnetBitString.FromWireBytes(vBytes[0], vBytes.Slice(1)));
        }
        if (!reader.TryReadClosingTag(2)) return false;

        parameter = new BacnetEventParameter.ChangeOfBitstring((uint)delay, mask, values.ToArray());
        return true;
    }

    private static bool TryDecodeChangeOfState(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;

        if (!reader.TryReadOpeningTag(1)) return false;
        var values = new List<BacnetPropertyStates>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var tag) && tag.IsClosingTagOf(1)) break;
            if (BacnetPropertyStatesCodec.TryDecode(ref reader, out var state)) values.Add(state);
            else break; 
        }
        if (!reader.TryReadClosingTag(1)) return false;

        parameter = new BacnetEventParameter.ChangeOfState((uint)delay, values.ToArray());
        return true;
    }

    private static bool TryDecodeChangeOfValue(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;

        if (!reader.TryReadOpeningTag(1)) return false;
        if (!reader.TryPeekTag(out var tag)) return false;
        
        BacnetEventParameter.CovCriteria criteria;
        if (tag.TagNumber == 0)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadBytes((int)tag.LengthValueType, out var b)) return false;
            criteria = BacnetEventParameter.CovCriteria.FromBitmask(BacnetBitString.FromWireBytes(b[0], b.Slice(1)));
        }
        else if (tag.TagNumber == 1)
        {
            if (!reader.TryReadContextReal(1, out var inc)) return false;
            criteria = BacnetEventParameter.CovCriteria.FromIncrement(inc);
        }
        else return false;

        if (!reader.TryReadClosingTag(1)) return false;

        parameter = new BacnetEventParameter.ChangeOfValue((uint)delay, criteria);
        return true;
    }

    private static bool TryDecodeCommandFailure(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 1, out var feedback)) return false;

        parameter = new BacnetEventParameter.CommandFailure((uint)delay, feedback);
        return true;
    }

    private static bool TryDecodeFloatingLimit(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 1, out var setpoint)) return false;
        if (!reader.TryReadContextReal(2, out var low)) return false;
        if (!reader.TryReadContextReal(3, out var high)) return false;
        if (!reader.TryReadContextReal(4, out var deadband)) return false;

        parameter = new BacnetEventParameter.FloatingLimit((uint)delay, setpoint, low, high, deadband);
        return true;
    }

    private static bool TryDecodeOutOfRange(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadContextReal(1, out var low)) return false;
        if (!reader.TryReadContextReal(2, out var high)) return false;
        if (!reader.TryReadContextReal(3, out var deadband)) return false;

        parameter = new BacnetEventParameter.OutOfRange((uint)delay, low, high, deadband);
        return true;
    }

    private static bool TryDecodeChangeOfLifeSafety(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;

        if (!reader.TryReadOpeningTag(1)) return false;
        var safetyAlarms = new System.Collections.Generic.List<BacnetLifeSafetyState>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t1) && t1.IsClosingTagOf(1)) break;
            if (!reader.TryReadEnumerated(out var e)) return false;
            safetyAlarms.Add((BacnetLifeSafetyState)e);
        }
        if (!reader.TryReadClosingTag(1)) return false;

        if (!reader.TryReadOpeningTag(2)) return false;
        var alarms = new System.Collections.Generic.List<BacnetLifeSafetyState>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t2) && t2.IsClosingTagOf(2)) break;
            if (!reader.TryReadEnumerated(out var e)) return false;
            alarms.Add((BacnetLifeSafetyState)e);
        }
        if (!reader.TryReadClosingTag(2)) return false;

        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 3, out var mode)) return false;

        parameter = new BacnetEventParameter.ChangeOfLifeSafety((uint)delay, safetyAlarms.ToArray(), alarms.ToArray(), mode);
        return true;
    }

    private static bool TryDecodeBufferReady(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var threshold)) return false;
        if (!reader.TryReadContextUnsigned(1, out var count)) return false;
        parameter = new BacnetEventParameter.BufferReady((uint)threshold, (uint)count);
        return true;
    }

    private static bool TryDecodeUnsignedRange(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadContextUnsigned(1, out var low)) return false;
        if (!reader.TryReadContextUnsigned(2, out var high)) return false;
        parameter = new BacnetEventParameter.UnsignedRange((uint)delay, (uint)low, (uint)high);
        return true;
    }

    private static bool TryDecodeAccessEvent(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadOpeningTag(0)) return false;
        var events = new System.Collections.Generic.List<BacnetAccessEvent>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t) && t.IsClosingTagOf(0)) break;
            if (!reader.TryReadEnumerated(out var e)) return false;
            events.Add((BacnetAccessEvent)e);
        }
        if (!reader.TryReadClosingTag(0)) return false;

        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 1, out var refTime)) return false;
        parameter = new BacnetEventParameter.AccessEvent(events.ToArray(), refTime);
        return true;
    }

    private static bool TryDecodeDoubleOutOfRange(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadContextDouble(1, out var low)) return false;
        if (!reader.TryReadContextDouble(2, out var high)) return false;
        if (!reader.TryReadContextDouble(3, out var deadband)) return false;
        parameter = new BacnetEventParameter.DoubleOutOfRange((uint)delay, low, high, deadband);
        return true;
    }

    private static bool TryDecodeSignedOutOfRange(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadContextSigned(1, out var low)) return false;
        if (!reader.TryReadContextSigned(2, out var high)) return false;
        if (!reader.TryReadContextUnsigned(3, out var deadband)) return false;
        parameter = new BacnetEventParameter.SignedOutOfRange((uint)delay, (int)low, (int)high, (uint)deadband);
        return true;
    }

    private static bool TryDecodeUnsignedOutOfRange(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadContextUnsigned(1, out var low)) return false;
        if (!reader.TryReadContextUnsigned(2, out var high)) return false;
        if (!reader.TryReadContextUnsigned(3, out var deadband)) return false;
        parameter = new BacnetEventParameter.UnsignedOutOfRange((uint)delay, (uint)low, (uint)high, (uint)deadband);
        return true;
    }

    private static bool TryDecodeChangeOfCharacterstring(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadOpeningTag(1)) return false;
        var values = new System.Collections.Generic.List<string>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t) && t.IsClosingTagOf(1)) break;
            if (!reader.TryReadCharacterString(out var s)) return false;
            values.Add(s);
        }
        if (!reader.TryReadClosingTag(1)) return false;
        parameter = new BacnetEventParameter.ChangeOfCharacterstring((uint)delay, values.ToArray());
        return true;
    }

    private static bool TryDecodeChangeOfStatusFlags(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 1) return false;
        if (!reader.TryReadBytes((int)tag.LengthValueType, out var b)) return false;
        
        // StatusFlags is a BitString (at least 2 bytes: 1 for unused trailing bits, 1+ for data)
        if (b.Length < 2) return false;
        parameter = new BacnetEventParameter.ChangeOfStatusFlags((uint)delay, (BacnetStatusFlags)b[1]);
        return true;
    }

    private static bool TryDecodeChangeOfDiscreteValue(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        parameter = new BacnetEventParameter.ChangeOfDiscreteValue((uint)delay);
        return true;
    }

    private static bool TryDecodeChangeOfTimer(ref BacnetReader reader, out BacnetEventParameter parameter)
    {
        parameter = null!;
        if (!reader.TryReadContextUnsigned(0, out var delay)) return false;
        if (!reader.TryReadOpeningTag(1)) return false;
        var states = new System.Collections.Generic.List<BacnetTimerState>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var t) && t.IsClosingTagOf(1)) break;
            if (!reader.TryReadEnumerated(out var e)) return false;
            states.Add((BacnetTimerState)e);
        }
        if (!reader.TryReadClosingTag(1)) return false;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryDecodeWrapped(ref reader, 2, out var refTime)) return false;

        parameter = new BacnetEventParameter.ChangeOfTimer((uint)delay, states.ToArray(), refTime);
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetEventParameter parameter)
    {
        if (parameter == null) return false;

        byte choiceTag = (byte)parameter.Choice;

        // Choice 20 (None) is a primitive NULL tag
        if (parameter.Choice == BacnetEventParameterChoice.None)
        {
            return writer.TryWriteContextTag(choiceTag, 0);
        }

        // Otherwise, it's a context-tagged constructed sequence
        if (!writer.TryWriteOpeningTag(choiceTag)) return false;

        bool success = parameter switch
        {
            BacnetEventParameter.ChangeOfBitstring cob => TryEncodeChangeOfBitstring(ref writer, cob),
            BacnetEventParameter.ChangeOfState cos => TryEncodeChangeOfState(ref writer, cos),
            BacnetEventParameter.ChangeOfValue cov => TryEncodeChangeOfValue(ref writer, cov),
            BacnetEventParameter.CommandFailure cf => TryEncodeCommandFailure(ref writer, cf),
            BacnetEventParameter.FloatingLimit fl => TryEncodeFloatingLimit(ref writer, fl),
            BacnetEventParameter.OutOfRange oor => TryEncodeOutOfRange(ref writer, oor),
            BacnetEventParameter.ChangeOfLifeSafety cols => TryEncodeChangeOfLifeSafety(ref writer, cols),
            BacnetEventParameter.BufferReady br => TryEncodeBufferReady(ref writer, br),
            BacnetEventParameter.UnsignedRange ur => TryEncodeUnsignedRange(ref writer, ur),
            BacnetEventParameter.AccessEvent ae => TryEncodeAccessEvent(ref writer, ae),
            BacnetEventParameter.DoubleOutOfRange door => TryEncodeDoubleOutOfRange(ref writer, door),
            BacnetEventParameter.SignedOutOfRange soor => TryEncodeSignedOutOfRange(ref writer, soor),
            BacnetEventParameter.UnsignedOutOfRange uoor => TryEncodeUnsignedOutOfRange(ref writer, uoor),
            BacnetEventParameter.ChangeOfCharacterstring cocs => TryEncodeChangeOfCharacterstring(ref writer, cocs),
            BacnetEventParameter.ChangeOfStatusFlags cosf => TryEncodeChangeOfStatusFlags(ref writer, cosf),
            BacnetEventParameter.ChangeOfDiscreteValue codv => TryEncodeChangeOfDiscreteValue(ref writer, codv),
            BacnetEventParameter.ChangeOfTimer cot => TryEncodeChangeOfTimer(ref writer, cot),
            _ => false
        };

        if (!success) return false;

        return writer.TryWriteClosingTag(choiceTag);
    }

    private static bool TryEncodeOutOfRange(ref BacnetWriter writer, BacnetEventParameter.OutOfRange oor)
    {
        if (!writer.TryWriteContextUnsigned(0, oor.TimeDelay)) return false;
        if (!writer.TryWriteContextReal(1, oor.LowLimit)) return false;
        if (!writer.TryWriteContextReal(2, oor.HighLimit)) return false;
        if (!writer.TryWriteContextReal(3, oor.Deadband)) return false;
        return true;
    }

    private static bool TryEncodeChangeOfState(ref BacnetWriter writer, BacnetEventParameter.ChangeOfState cos)
    {
        if (!writer.TryWriteContextUnsigned(0, cos.TimeDelay)) return false;
        if (!writer.TryWriteOpeningTag(1)) return false;
        foreach (var state in cos.ListOfValues.ToArray())
        {
            if (!BacnetPropertyStatesCodec.TryEncode(ref writer, state)) return false;
        }
        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    private static bool TryEncodeChangeOfBitstring(ref BacnetWriter writer, BacnetEventParameter.ChangeOfBitstring cob)
    {
        if (!writer.TryWriteContextUnsigned(0, cob.TimeDelay)) return false;
        if (!writer.TryWriteContextBitString(1, cob.Bitmask)) return false;
        if (!writer.TryWriteOpeningTag(2)) return false;
        foreach (var value in cob.ListOfBitstringValues.ToArray())
        {
            if (!writer.TryWriteBitString(value)) return false;
        }
        return writer.TryWriteClosingTag(2);
    }

    private static bool TryEncodeChangeOfValue(ref BacnetWriter writer, BacnetEventParameter.ChangeOfValue cov)
    {
        if (!writer.TryWriteContextUnsigned(0, cov.TimeDelay)) return false;
        if (!writer.TryWriteOpeningTag(1)) return false;
        if (cov.Criteria.IsBitmask)
        {
            if (!writer.TryWriteContextBitString(0, cov.Criteria.Bitmask)) return false;
        }
        else
        {
            if (!writer.TryWriteContextReal(1, cov.Criteria.ReferencedPropertyIncrement)) return false;
        }
        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    private static bool TryEncodeCommandFailure(ref BacnetWriter writer, BacnetEventParameter.CommandFailure cf)
    {
        if (!writer.TryWriteContextUnsigned(0, cf.TimeDelay)) return false;
        return BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 1, cf.FeedbackPropertyReference);
    }

    private static bool TryEncodeFloatingLimit(ref BacnetWriter writer, BacnetEventParameter.FloatingLimit fl)
    {
        if (!writer.TryWriteContextUnsigned(0, fl.TimeDelay)) return false;
        if (!BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 1, fl.SetpointReference)) return false;
        if (!writer.TryWriteContextReal(2, fl.LowDiffLimit)) return false;
        if (!writer.TryWriteContextReal(3, fl.HighDiffLimit)) return false;
        if (!writer.TryWriteContextReal(4, fl.Deadband)) return false;
        return true;
    }

    private static bool TryEncodeChangeOfLifeSafety(ref BacnetWriter writer, BacnetEventParameter.ChangeOfLifeSafety cols)
    {
        if (!writer.TryWriteContextUnsigned(0, cols.TimeDelay)) return false;

        if (!writer.TryWriteOpeningTag(1)) return false;
        foreach (var value in cols.ListOfLifeSafetyAlarmValues.ToArray())
        {
            if (!writer.TryWriteEnumerated((uint)value)) return false;
        }
        if (!writer.TryWriteClosingTag(1)) return false;

        if (!writer.TryWriteOpeningTag(2)) return false;
        foreach (var value in cols.ListOfAlarmValues.ToArray())
        {
            if (!writer.TryWriteEnumerated((uint)value)) return false;
        }
        if (!writer.TryWriteClosingTag(2)) return false;

        return BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 3, cols.ModePropertyReference);
    }

    private static bool TryEncodeBufferReady(ref BacnetWriter writer, BacnetEventParameter.BufferReady br)
    {
        if (!writer.TryWriteContextUnsigned(0, br.NotificationThreshold)) return false;
        return writer.TryWriteContextUnsigned(1, br.PreviousNotificationCount);
    }

    private static bool TryEncodeUnsignedRange(ref BacnetWriter writer, BacnetEventParameter.UnsignedRange ur)
    {
        if (!writer.TryWriteContextUnsigned(0, ur.TimeDelay)) return false;
        if (!writer.TryWriteContextUnsigned(1, ur.LowLimit)) return false;
        return writer.TryWriteContextUnsigned(2, ur.HighLimit);
    }

    private static bool TryEncodeAccessEvent(ref BacnetWriter writer, BacnetEventParameter.AccessEvent ae)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var evt in ae.ListOfAccessEvents.ToArray())
        {
            if (!writer.TryWriteEnumerated((uint)evt)) return false;
        }
        if (!writer.TryWriteClosingTag(0)) return false;
        return BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 1, ae.AccessEventTimeReference);
    }

    private static bool TryEncodeDoubleOutOfRange(ref BacnetWriter writer, BacnetEventParameter.DoubleOutOfRange door)
    {
        if (!writer.TryWriteContextUnsigned(0, door.TimeDelay)) return false;
        if (!writer.TryWriteContextDouble(1, door.LowLimit)) return false;
        if (!writer.TryWriteContextDouble(2, door.HighLimit)) return false;
        return writer.TryWriteContextDouble(3, door.Deadband);
    }

    private static bool TryEncodeSignedOutOfRange(ref BacnetWriter writer, BacnetEventParameter.SignedOutOfRange soor)
    {
        if (!writer.TryWriteContextUnsigned(0, soor.TimeDelay)) return false;
        if (!writer.TryWriteContextSigned(1, soor.LowLimit)) return false;
        if (!writer.TryWriteContextSigned(2, soor.HighLimit)) return false;
        return writer.TryWriteContextUnsigned(3, soor.Deadband);
    }

    private static bool TryEncodeUnsignedOutOfRange(ref BacnetWriter writer, BacnetEventParameter.UnsignedOutOfRange uoor)
    {
        if (!writer.TryWriteContextUnsigned(0, uoor.TimeDelay)) return false;
        if (!writer.TryWriteContextUnsigned(1, uoor.LowLimit)) return false;
        if (!writer.TryWriteContextUnsigned(2, uoor.HighLimit)) return false;
        return writer.TryWriteContextUnsigned(3, uoor.Deadband);
    }

    private static bool TryEncodeChangeOfCharacterstring(ref BacnetWriter writer, BacnetEventParameter.ChangeOfCharacterstring cocs)
    {
        if (!writer.TryWriteContextUnsigned(0, cocs.TimeDelay)) return false;
        if (!writer.TryWriteOpeningTag(1)) return false;
        foreach (var value in cocs.ListOfAlarmValues.ToArray())
        {
            if (!writer.TryWriteCharacterString(value)) return false;
        }
        return writer.TryWriteClosingTag(1);
    }

    private static bool TryEncodeChangeOfStatusFlags(ref BacnetWriter writer, BacnetEventParameter.ChangeOfStatusFlags cosf)
    {
        if (!writer.TryWriteContextUnsigned(0, cosf.TimeDelay)) return false;
        var flags = cosf.SelectedFlags;
        var bitString = BacnetBitString.FromBits(new[]
        {
            flags.HasFlag(BacnetStatusFlags.InAlarm),
            flags.HasFlag(BacnetStatusFlags.Fault),
            flags.HasFlag(BacnetStatusFlags.Overridden),
            flags.HasFlag(BacnetStatusFlags.OutOfService)
        });
        return writer.TryWriteContextBitString(1, bitString);
    }

    private static bool TryEncodeChangeOfDiscreteValue(ref BacnetWriter writer, BacnetEventParameter.ChangeOfDiscreteValue codv) =>
        writer.TryWriteContextUnsigned(0, codv.TimeDelay);

    private static bool TryEncodeChangeOfTimer(ref BacnetWriter writer, BacnetEventParameter.ChangeOfTimer cot)
    {
        if (!writer.TryWriteContextUnsigned(0, cot.TimeDelay)) return false;
        if (!writer.TryWriteOpeningTag(1)) return false;
        foreach (var state in cot.AlarmValues.ToArray())
        {
            if (!writer.TryWriteEnumerated((uint)state)) return false;
        }
        if (!writer.TryWriteClosingTag(1)) return false;
        return BacnetDeviceObjectPropertyReferenceCodec.TryEncodeWrapped(ref writer, 2, cot.UpdateTimeReference);
    }
}
