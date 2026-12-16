using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

public static class AlarmAndEventCodec
{
    public static bool TryDecodeAcknowledgeAlarm(ref BacnetReader reader, out BacnetConfirmedServiceRequest.AcknowledgeAlarm? request)
    {
        request = null;

        if (!reader.TryReadContextUnsigned(0, out ulong processId)) return false;
        if (!reader.TryReadContextObjectId(1, out var eventObjectId)) return false;
        if (!reader.TryReadContextEnumerated(2, out uint eventStateRaw)) return false;

        if (!reader.TryReadOpeningTag(3)) return false;
        if (!BacnetTimeStampCodec.TryDecode(ref reader, out var timestamp)) return false;
        if (!reader.TryReadClosingTag(3)) return false;

        if (!reader.TryReadContextCharacterString(4, out var ackSource)) return false;

        if (!reader.TryReadOpeningTag(5)) return false;
        if (!BacnetTimeStampCodec.TryDecode(ref reader, out var timeOfAck)) return false;
        if (!reader.TryReadClosingTag(5)) return false;

        request = new BacnetConfirmedServiceRequest.AcknowledgeAlarm(
            (uint)processId,
            eventObjectId,
            (BacnetEventState)eventStateRaw,
            timestamp,
            ackSource,
            timeOfAck);
        return true;
    }

    public static bool TryDecodeGetEventInformation(ref BacnetReader reader, out BacnetConfirmedServiceRequest.GetEventInformation? request)
    {
        request = null;
        BacnetObjectId? lastReceived = null;

        if (reader.TryPeekTag(out var tag) && tag.IsContextSpecific && tag.TagNumber == 0 && !tag.IsOpeningTag && !tag.IsClosingTag)
        {
            if (!reader.TryReadContextObjectId(0, out var objectId)) return false;
            lastReceived = objectId;
        }

        request = new BacnetConfirmedServiceRequest.GetEventInformation(lastReceived);
        return true;
    }

    public static bool TryDecodeGetEnrollmentSummary(ref BacnetReader reader, out BacnetConfirmedServiceRequest.GetEnrollmentSummary? request)
    {
        request = null;

        if (!reader.TryReadContextEnumerated(0, out uint ackFilterRaw)) return false;
        var ackFilter = (BacnetConfirmedServiceRequest.GetEnrollmentSummary.AcknowledgmentFilterType)ackFilterRaw;

        BacnetRecipientProcess? enrollmentFilter = null;
        if (reader.TryPeekTag(out var tag1) && tag1.IsContextSpecific && tag1.TagNumber == 1 && tag1.IsOpeningTag)
        {
            if (!TryDecodeRecipientProcess(ref reader, 1, out var recipientProcess)) return false;
            enrollmentFilter = recipientProcess;
        }

        BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType? eventStateFilter = null;
        if (reader.TryPeekTag(out var tag2) && tag2.IsContextSpecific && tag2.TagNumber == 2)
        {
            if (!reader.TryReadContextEnumerated(2, out uint eventStateRaw)) return false;
            eventStateFilter = (BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType)eventStateRaw;
        }

        BacnetEventType? eventTypeFilter = null;
        if (reader.TryPeekTag(out var tag3) && tag3.IsContextSpecific && tag3.TagNumber == 3)
        {
            if (!reader.TryReadContextEnumerated(3, out uint eventTypeRaw)) return false;
            eventTypeFilter = (BacnetEventType)eventTypeRaw;
        }

        (byte MinPriority, byte MaxPriority)? priorityFilter = null;
        if (reader.TryPeekTag(out var tag4) && tag4.IsContextSpecific && tag4.TagNumber == 4 && tag4.IsOpeningTag)
        {
            if (!reader.TryReadOpeningTag(4)) return false;
            if (!reader.TryReadTag(out var minTag) || minTag.TagNumber != (byte)BacnetApplicationTags.UnsignedInt) return false;
            if (!reader.TryReadUnsigned(minTag.LengthValueType, out ulong minPriority)) return false;
            if (!reader.TryReadTag(out var maxTag) || maxTag.TagNumber != (byte)BacnetApplicationTags.UnsignedInt) return false;
            if (!reader.TryReadUnsigned(maxTag.LengthValueType, out ulong maxPriority)) return false;
            if (!reader.TryReadClosingTag(4)) return false;
            priorityFilter = ((byte)minPriority, (byte)maxPriority);
        }

        uint? notificationClassFilter = null;
        if (reader.TryPeekTag(out var tag5) && tag5.IsContextSpecific && tag5.TagNumber == 5)
        {
            if (!reader.TryReadContextUnsigned(5, out ulong ncFilter)) return false;
            notificationClassFilter = (uint)ncFilter;
        }

        request = new BacnetConfirmedServiceRequest.GetEnrollmentSummary(
            ackFilter,
            enrollmentFilter,
            eventStateFilter,
            eventTypeFilter,
            priorityFilter,
            notificationClassFilter);
        return true;
    }

    /// <summary>
    /// GetAlarmSummary-ACK (Clause 13.10.1.2): SEQUENCE OF { objectIdentifier, alarmState,
    /// acknowledgedTransitions }, all application-tagged.
    /// </summary>
    public static bool TryEncodeGetAlarmSummaryAck(ref BacnetWriter writer, BacnetConfirmedServiceAck.GetAlarmSummary ack)
    {
        foreach (var summary in ack.Summaries.Span)
        {
            if (!writer.TryWriteObjectId(summary.ObjectIdentifier)) return false;
            if (!writer.TryWriteEnumerated((uint)summary.AlarmState)) return false;
            if (!writer.TryWriteBitString(ToBitString(summary.AcknowledgedTransitions))) return false;
        }
        return true;
    }
    /// <summary>
    /// GetEnrollmentSummary-ACK (Clause 13.11.1.2): SEQUENCE OF { objectIdentifier, eventType,
    /// eventState, priority, notificationClass OPTIONAL }, all application-tagged.
    /// </summary>
    public static bool TryEncodeGetEnrollmentSummaryAck(ref BacnetWriter writer, BacnetConfirmedServiceAck.GetEnrollmentSummary ack)
    {
        foreach (var summary in ack.Summaries.Span)
        {
            if (!writer.TryWriteObjectId(summary.ObjectIdentifier)) return false;
            if (!writer.TryWriteEnumerated((uint)summary.EventType)) return false;
            if (!writer.TryWriteEnumerated((uint)summary.EventState)) return false;
            if (!writer.TryWriteUnsigned(summary.Priority)) return false;
            if (summary.NotificationClass.HasValue && !writer.TryWriteUnsigned(summary.NotificationClass.Value)) return false;
        }
        return true;
    }
    /// <summary>
    /// GetEventInformation-ACK (Clause 13.12.1.3): listOfEventSummaries [0] SEQUENCE OF
    /// { [0] object, [1] state, [2] acked transitions, [3] timestamps, [4] notify type,
    /// [5] event enable, [6] priorities }, then moreEvents [1].
    /// </summary>
    public static bool TryEncodeGetEventInformationAck(ref BacnetWriter writer, BacnetConfirmedServiceAck.GetEventInformation ack)
    {
        if (!writer.TryWriteOpeningTag(0)) return false;
        foreach (var summary in ack.ListOfEventSummaries.Span)
        {
            if (!writer.TryWriteContextObjectId(0, summary.ObjectIdentifier)) return false;
            if (!writer.TryWriteContextEnumerated(1, (uint)summary.EventState)) return false;
            if (!writer.TryWriteContextBitString(2, ToBitString(summary.AcknowledgedTransitions))) return false;
            if (!writer.TryWriteOpeningTag(3)) return false;
            foreach (var timestamp in summary.EventTimestamps.Span)
            {
                if (!BacnetTimeStampCodec.TryEncode(ref writer, timestamp)) return false;
            }
            if (!writer.TryWriteClosingTag(3)) return false;
            if (!writer.TryWriteContextEnumerated(4, (uint)summary.NotifyType)) return false;
            if (!writer.TryWriteContextBitString(5, ToBitString(summary.EventEnable))) return false;
            if (!writer.TryWriteOpeningTag(6)) return false;
            foreach (var priority in summary.EventPriorities.Span)
            {
                if (!writer.TryWriteUnsigned(priority)) return false;
            }
            if (!writer.TryWriteClosingTag(6)) return false;
        }
        if (!writer.TryWriteClosingTag(0)) return false;
        return writer.TryWriteBooleanContext(1, ack.MoreEvents);
    }    private static bool TryDecodeRecipientProcess(ref BacnetReader reader, byte contextTag, out BacnetRecipientProcess recipientProcess)
    {
        recipientProcess = default;
        if (!reader.TryReadOpeningTag(contextTag)) return false;

        if (!reader.TryReadOpeningTag(0)) return false;
        if (!reader.TryReadTag(out var choiceTag)) return false;

        BacnetRecipient recipient;
        if (choiceTag.IsContextSpecific && choiceTag.TagNumber == 0)
        {
            if (!reader.TryReadObjectId(out var deviceId)) return false;
            recipient = new BacnetRecipient(deviceId);
        }
        else if (choiceTag.IsContextSpecific && choiceTag.TagNumber == 1 && choiceTag.IsOpeningTag)
        {
            if (!BacnetAddressCodec.TryDecode(ref reader, out var address)) return false;
            if (!reader.TryReadTag(out var closing) || !closing.IsClosingTagOf(1)) return false;
            recipient = new BacnetRecipient(address);
        }
        else
        {
            return false;
        }

        if (!reader.TryReadClosingTag(0)) return false;
        if (!reader.TryReadContextUnsigned(1, out ulong processId)) return false;
        if (!reader.TryReadClosingTag(contextTag)) return false;

        recipientProcess = new BacnetRecipientProcess(recipient, (uint)processId);
        return true;
    }

    private static BacnetBitString ToBitString(BacnetEventTransitionBits bits)
    {
        return BacnetBitString.FromBits(new[]
        {
            bits.HasFlag(BacnetEventTransitionBits.ToOffnormal),
            bits.HasFlag(BacnetEventTransitionBits.ToFault),
            bits.HasFlag(BacnetEventTransitionBits.ToNormal)
        });
    }
}
