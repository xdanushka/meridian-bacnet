using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Client side of the alarm and event services (Clause 13): request encoders and ACK decoders
/// that <see cref="AlarmAndEventCodec"/> (the server side) does not provide.
/// </summary>
/// <remarks>
/// The ACK decoders accept the standard encodings and also the variants written by
/// <see cref="AlarmAndEventCodec"/> (each summary wrapped in [0], application-tagged
/// moreEvents), so the Explorer can be tested against the simulator.
/// </remarks>
public static class AlarmAndEventClientCodec
{
    /// <summary>AcknowledgeAlarm-Request (Clause 13.5.1).</summary>
    public static bool TryEncodeAcknowledgeAlarm(ref BacnetWriter writer, BacnetConfirmedServiceRequest.AcknowledgeAlarm request)
    {
        if (!writer.TryWriteContextUnsigned(0, request.AcknowledgingProcessIdentifier)) return false;
        if (!writer.TryWriteContextObjectId(1, request.EventObjectIdentifier)) return false;
        if (!writer.TryWriteContextEnumerated(2, (uint)request.EventStateAcknowledged)) return false;
        if (!writer.TryWriteOpeningTag(3)) return false;
        if (!BacnetTimeStampCodec.TryEncode(ref writer, request.Timestamp)) return false;
        if (!writer.TryWriteClosingTag(3)) return false;
        if (!writer.TryWriteContextCharacterString(4, request.AcknowledgmentSource)) return false;
        if (!writer.TryWriteOpeningTag(5)) return false;
        if (!BacnetTimeStampCodec.TryEncode(ref writer, request.TimeOfAcknowledgment)) return false;
        return writer.TryWriteClosingTag(5);
    }

    /// <summary>GetEventInformation-Request (Clause 13.12.1): optional [0] last received object.</summary>
    public static bool TryEncodeGetEventInformation(ref BacnetWriter writer, BacnetConfirmedServiceRequest.GetEventInformation request) =>
        request.LastReceivedObjectIdentifier is not { } last || writer.TryWriteContextObjectId(0, last);

    /// <summary>GetEventInformation-ACK (Clause 13.12.1.3).</summary>
    public static bool TryDecodeGetEventInformationAck(ref BacnetReader reader, out BacnetConfirmedServiceAck.GetEventInformation? ack)
    {
        ack = null;
        var summaries = new List<BacnetConfirmedServiceAck.GetEventInformation.EventSummary>();
        if (!reader.TryReadOpeningTag(0)) return false;

        while (true)
        {
            if (!reader.TryPeekTag(out var tag)) return false;
            if (tag.IsClosingTagOf(0))
            {
                reader.TryReadTag(out _);
                // Simulator variant: every summary in its own [0] ... [0] wrapper.
                if (reader.TryPeekTag(out var next) && next.IsOpeningTag && next.TagNumber == 0)
                {
                    reader.TryReadTag(out _);
                    continue;
                }

                break;
            }

            if (!TryDecodeEventSummary(ref reader, out var summary)) return false;
            summaries.Add(summary);
        }

        var moreEvents = false;
        if (reader.TryPeekTag(out var more))
        {
            if (more.IsContextSpecific && more.TagNumber == 1)
            {
                if (!reader.TryReadContextBoolean(1, out moreEvents)) return false;
            }
            else if (BacnetValueCodec.TryReadApplicationValue(ref reader, out var value) && value.RawValue is bool b)
            {
                moreEvents = b;
            }
        }

        ack = new BacnetConfirmedServiceAck.GetEventInformation(summaries.ToArray(), moreEvents);
        return true;
    }

    /// <summary>GetAlarmSummary-ACK (Clause 13.10.1.2): a list of application-tagged triples.</summary>
    public static bool TryDecodeGetAlarmSummaryAck(ref BacnetReader reader, out BacnetConfirmedServiceAck.GetAlarmSummary? ack)
    {
        ack = null;
        var summaries = new List<BacnetConfirmedServiceAck.GetAlarmSummary.AlarmSummary>();
        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryPeekTag(out var tag)) return false;
            BacnetObjectId objectId;
            uint state;
            BacnetBitString acked;
            if (tag.IsOpeningTag && tag.TagNumber == 0)
            {
                // Simulator variant: [0] { [0] object, [1] state, [2] acked transitions } [0].
                reader.TryReadTag(out _);
                if (!reader.TryReadContextObjectId(0, out objectId)) return false;
                if (!reader.TryReadContextEnumerated(1, out state)) return false;
                if (!reader.TryReadContextBitString(2, out acked)) return false;
                if (!reader.TryReadClosingTag(0)) return false;
            }
            else
            {
                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var id) || id.RawValue is not BacnetObjectId oid) return false;
                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var st)) return false;
                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var bits) || bits.RawValue is not BacnetBitString bs) return false;
                objectId = oid;
                state = Convert.ToUInt32(st.RawValue);
                acked = bs;
            }

            summaries.Add(new BacnetConfirmedServiceAck.GetAlarmSummary.AlarmSummary(objectId, (BacnetEventState)state, ToTransitionBits(acked)));
        }

        ack = new BacnetConfirmedServiceAck.GetAlarmSummary(summaries.ToArray());
        return true;
    }

    private static bool TryDecodeEventSummary(ref BacnetReader reader, out BacnetConfirmedServiceAck.GetEventInformation.EventSummary summary)
    {
        summary = default;
        if (!reader.TryReadContextObjectId(0, out var objectId)) return false;
        if (!reader.TryReadContextEnumerated(1, out var state)) return false;
        if (!reader.TryReadContextBitString(2, out var acked)) return false;

        if (!reader.TryReadOpeningTag(3)) return false;
        var timestamps = new BacnetTimeStamp[3];
        for (var i = 0; i < 3; i++)
        {
            if (!BacnetTimeStampCodec.TryDecode(ref reader, out timestamps[i])) return false;
        }

        if (!reader.TryReadClosingTag(3)) return false;
        if (!reader.TryReadContextEnumerated(4, out var notifyType)) return false;
        if (!reader.TryReadContextBitString(5, out var enable)) return false;

        if (!reader.TryReadOpeningTag(6)) return false;
        var priorities = new uint[3];
        for (var i = 0; i < 3; i++)
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var priority)) return false;
            priorities[i] = Convert.ToUInt32(priority.RawValue);
        }

        if (!reader.TryReadClosingTag(6)) return false;
        summary = new BacnetConfirmedServiceAck.GetEventInformation.EventSummary(
            objectId, (BacnetEventState)state, ToTransitionBits(acked), timestamps,
            (BacnetNotifyType)notifyType, ToTransitionBits(enable), priorities);
        return true;
    }

    private static BacnetEventTransitionBits ToTransitionBits(BacnetBitString bits)
    {
        var result = BacnetEventTransitionBits.None;
        if (bits[0]) result |= BacnetEventTransitionBits.ToOffnormal;
        if (bits[1]) result |= BacnetEventTransitionBits.ToFault;
        if (bits[2]) result |= BacnetEventTransitionBits.ToNormal;
        return result;
    }
}
