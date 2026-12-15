using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles serialization and deserialization of ConfirmedEventNotification and UnconfirmedEventNotification services.
/// Defined in ASHRAE 135-2020 Clause 13.7.
/// </summary>
public static class EventNotificationCodec
{
    public static bool TryEncodeUnconfirmed(
        ref BacnetWriter writer,
        BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification request)
    {
        // [0] processIdentifier
        if (!writer.TryWriteContextUnsigned(0, request.ProcessIdentifier)) return false;

        // [1] initiatingDeviceIdentifier
        if (!writer.TryWriteContextObjectId(1, request.InitiatingDeviceIdentifier)) return false;

        // [2] eventObjectIdentifier
        if (!writer.TryWriteContextObjectId(2, request.EventObjectIdentifier)) return false;

        // [3] timestamp
        if (!writer.TryWriteOpeningTag(3)) return false;
        if (!BacnetTimeStampCodec.TryEncode(ref writer, request.Timestamp)) return false;
        if (!writer.TryWriteClosingTag(3)) return false;

        // [4] notificationClass
        if (!writer.TryWriteContextUnsigned(4, request.NotificationClass)) return false;

        // [5] priority
        if (!writer.TryWriteContextUnsigned(5, request.Priority)) return false;

        // [6] eventType
        if (!writer.TryWriteContextEnumerated(6, (uint)request.EventType)) return false;

        // [7] messageText (Optional)
        if (request.MessageText != null)
        {
            if (!writer.TryWriteContextCharacterString(7, request.MessageText)) return false;
        }

        // [8] notifyType
        if (!writer.TryWriteContextEnumerated(8, (uint)request.NotifyType)) return false;

        // [9] ackRequired (Optional)
        if (request.AckRequired.HasValue)
        {
            if (!writer.TryWriteBooleanContext(9, request.AckRequired.Value)) return false;
        }

        // [10] fromState (Optional)
        if (request.FromState.HasValue)
        {
            if (!writer.TryWriteContextEnumerated(10, (uint)request.FromState.Value)) return false;
        }

        // [11] toState
        if (!writer.TryWriteContextEnumerated(11, (uint)request.ToState)) return false;

        // [12] eventValues (Optional)
        if (request.EventValues != null)
        {
            if (!TryEncodeEventValues(ref writer, 12, request.EventValues)) return false;
        }

        return true;
    }

    public static bool TryEncodeConfirmed(
        ref BacnetWriter writer,
        BacnetConfirmedServiceRequest.ConfirmedEventNotification request)
    {
        // [0] processIdentifier
        if (!writer.TryWriteContextUnsigned(0, request.ProcessIdentifier)) return false;

        // [1] initiatingDeviceIdentifier
        if (!writer.TryWriteContextObjectId(1, request.InitiatingDeviceIdentifier)) return false;

        // [2] eventObjectIdentifier
        if (!writer.TryWriteContextObjectId(2, request.EventObjectIdentifier)) return false;

        // [3] timestamp
        if (!writer.TryWriteOpeningTag(3)) return false;
        if (!BacnetTimeStampCodec.TryEncode(ref writer, request.Timestamp)) return false;
        if (!writer.TryWriteClosingTag(3)) return false;

        // [4] notificationClass
        if (!writer.TryWriteContextUnsigned(4, request.NotificationClass)) return false;

        // [5] priority
        if (!writer.TryWriteContextUnsigned(5, request.Priority)) return false;

        // [6] eventType
        if (!writer.TryWriteContextEnumerated(6, (uint)request.EventType)) return false;

        // [7] messageText (Optional)
        if (request.MessageText != null)
        {
            if (!writer.TryWriteContextCharacterString(7, request.MessageText)) return false;
        }

        // [8] notifyType
        if (!writer.TryWriteContextEnumerated(8, (uint)request.NotifyType)) return false;

        // [9] ackRequired (Optional)
        if (request.AckRequired.HasValue)
        {
            if (!writer.TryWriteBooleanContext(9, request.AckRequired.Value)) return false;
        }

        // [10] fromState (Optional)
        if (request.FromState.HasValue)
        {
            if (!writer.TryWriteContextEnumerated(10, (uint)request.FromState.Value)) return false;
        }

        // [11] toState
        if (!writer.TryWriteContextEnumerated(11, (uint)request.ToState)) return false;

        // [12] eventValues (Optional)
        if (request.EventValues != null)
        {
            if (!TryEncodeEventValues(ref writer, 12, request.EventValues)) return false;
        }

        return true;
    }

    private static bool TryEncodeEventValues(
        ref BacnetWriter writer,
        byte contextTag,
        BacnetNotificationParameters parameters)
    {
        if (!writer.TryWriteOpeningTag(contextTag)) return false;

        if (parameters.Choice == BacnetEventParameterChoice.OutOfRange)
        {
            // choice 5: out-of-range
            if (!writer.TryWriteOpeningTag(5)) return false;

            // exceeding-value: tag 0 REAL
            if (!writer.TryWriteContextReal(0, parameters.ExceedingValue ?? 0.0f)) return false;

            // status-flags: tag 1 BitString
            if (!writer.TryWriteContextBitString(1, parameters.OutOfRangeStatusFlags ?? default)) return false;

            // deadband: tag 2 REAL
            if (!writer.TryWriteContextReal(2, parameters.Deadband ?? 0.0f)) return false;

            // exceeded-limit: tag 3 REAL
            if (!writer.TryWriteContextReal(3, parameters.ExceededLimit ?? 0.0f)) return false;

            if (!writer.TryWriteClosingTag(5)) return false;
        }
        else if (parameters.Choice == BacnetEventParameterChoice.ChangeOfState)
        {
            // choice 1: change-of-state
            if (!writer.TryWriteOpeningTag(1)) return false;

            // new-state: tag 0 PropertyStates
            if (!writer.TryWriteOpeningTag(0)) return false;
            
            BacnetPropertyStates propState;
            if (parameters.NewState.HasValue)
            {
                if (parameters.NewState.Value <= 1)
                {
                    propState = BacnetPropertyStates.FromBinaryValue((BacnetBinaryPV)parameters.NewState.Value);
                }
                else
                {
                    propState = BacnetPropertyStates.FromUnsigned(parameters.NewState.Value);
                }
                if (!BacnetPropertyStatesCodec.TryEncode(ref writer, propState)) return false;
            }
            if (!writer.TryWriteClosingTag(0)) return false;

            // status-flags: tag 1 BitString
            if (!writer.TryWriteContextBitString(1, parameters.ChangeOfStateStatusFlags ?? default)) return false;

            if (!writer.TryWriteClosingTag(1)) return false;
        }
        else if (parameters.Choice == BacnetEventParameterChoice.BufferReady)
        {
            if (!writer.TryWriteOpeningTag(10)) return false;
            if (!writer.TryWriteContextUnsigned(0, parameters.BufferReadyNotificationThreshold ?? 0)) return false;
            if (!writer.TryWriteContextUnsigned(1, parameters.BufferReadyPreviousNotificationCount ?? 0)) return false;
            if (!writer.TryWriteClosingTag(10)) return false;
        }
        else
        {
            // fallback: raw payload
            if (parameters.Payload.Length > 0)
            {
                if (!writer.TryWriteBytes(parameters.Payload.Span)) return false;
            }
        }

        if (!writer.TryWriteClosingTag(contextTag)) return false;
        return true;
    }

    public static bool TryDecodeUnconfirmed(
        ref BacnetReader reader,
        out BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification? request)
    {
        request = null;
        if (!TryDecodeCommon(ref reader, out var processId, out var initiatingDeviceId, out var eventObjectId, out var timestamp, out var notificationClass, out var priority, out var eventType, out var messageText, out var notifyType, out var ackRequired, out var fromState, out var toState, out var eventValues))
        {
            return false;
        }

        request = new BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification(
            processId, initiatingDeviceId, eventObjectId, timestamp, notificationClass, priority, eventType, notifyType, toState, messageText, ackRequired, fromState, eventValues);
        return true;
    }

    public static bool TryDecodeConfirmed(
        ref BacnetReader reader,
        out BacnetConfirmedServiceRequest.ConfirmedEventNotification? request)
    {
        request = null;
        if (!TryDecodeCommon(ref reader, out var processId, out var initiatingDeviceId, out var eventObjectId, out var timestamp, out var notificationClass, out var priority, out var eventType, out var messageText, out var notifyType, out var ackRequired, out var fromState, out var toState, out var eventValues))
        {
            return false;
        }

        request = new BacnetConfirmedServiceRequest.ConfirmedEventNotification(
            processId, initiatingDeviceId, eventObjectId, timestamp, notificationClass, priority, eventType, notifyType, toState, messageText, ackRequired, fromState, eventValues);
        return true;
    }

    private static bool TryDecodeCommon(
        ref BacnetReader reader,
        out uint processId,
        out BacnetObjectId initiatingDeviceId,
        out BacnetObjectId eventObjectId,
        out BacnetTimeStamp timestamp,
        out uint notificationClass,
        out byte priority,
        out BacnetEventType eventType,
        out string? messageText,
        out BacnetNotifyType notifyType,
        out bool? ackRequired,
        out BacnetEventState? fromState,
        out BacnetEventState toState,
        out BacnetNotificationParameters? eventValues)
    {
        processId = 0;
        initiatingDeviceId = default;
        eventObjectId = default;
        timestamp = default;
        notificationClass = 0;
        priority = 0;
        eventType = default;
        messageText = null;
        notifyType = default;
        ackRequired = null;
        fromState = null;
        toState = default;
        eventValues = null;

        // [0] processIdentifier
        if (!reader.TryReadContextUnsigned(0, out ulong procId)) return false;
        processId = (uint)procId;

        // [1] initiatingDeviceIdentifier
        if (!reader.TryReadTag(out var tag1) || tag1.TagNumber != 1 || !tag1.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out initiatingDeviceId)) return false;

        // [2] eventObjectIdentifier
        if (!reader.TryReadTag(out var tag2) || tag2.TagNumber != 2 || !tag2.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out eventObjectId)) return false;

        // [3] timestamp
        if (!reader.TryReadTag(out var tag3) || tag3.TagNumber != 3 || !tag3.IsOpeningTag) return false;
        if (!BacnetTimeStampCodec.TryDecode(ref reader, out timestamp)) return false;
        if (!reader.TryReadClosingTag(3)) return false;

        // [4] notificationClass
        if (!reader.TryReadContextUnsigned(4, out ulong nc)) return false;
        notificationClass = (uint)nc;

        // [5] priority
        if (!reader.TryReadContextUnsigned(5, out ulong prio)) return false;
        priority = (byte)prio;

        // [6] eventType
        if (!reader.TryReadContextEnumerated(6, out uint et)) return false;
        eventType = (BacnetEventType)et;

        // [7] messageText (Optional)
        if (reader.TryPeekTag(out var tag7) && tag7.TagNumber == 7 && tag7.IsContextSpecific)
        {
            if (!reader.TryReadContextCharacterString(7, out var text)) return false;
            messageText = text;
        }

        // [8] notifyType
        if (!reader.TryReadContextEnumerated(8, out uint nt)) return false;
        notifyType = (BacnetNotifyType)nt;

        // [9] ackRequired (Optional)
        if (reader.TryPeekTag(out var tag9) && tag9.TagNumber == 9 && tag9.IsContextSpecific)
        {
            if (!reader.TryReadContextBoolean(9, out bool ack)) return false;
            ackRequired = ack;
        }

        // [10] fromState (Optional)
        if (reader.TryPeekTag(out var tag10) && tag10.TagNumber == 10 && tag10.IsContextSpecific)
        {
            if (!reader.TryReadContextEnumerated(10, out uint fs)) return false;
            fromState = (BacnetEventState)fs;
        }

        // [11] toState
        if (!reader.TryReadContextEnumerated(11, out uint ts)) return false;
        toState = (BacnetEventState)ts;

        // [12] eventValues (Optional)
        if (reader.TryPeekTag(out var tag12) && tag12.TagNumber == 12 && tag12.IsOpeningTag)
        {
            reader.TryReadTag(out _); // consume opening 12
            if (!reader.TryReadTag(out var tagChoice) || !tagChoice.IsOpeningTag) return false;
            
            var choice = (BacnetEventParameterChoice)tagChoice.TagNumber;
            if (choice == BacnetEventParameterChoice.OutOfRange)
            {
                if (!reader.TryReadContextReal(0, out float exVal)) return false;
                if (!reader.TryReadContextBitString(1, out var flags)) return false;
                if (!reader.TryReadContextReal(2, out float db)) return false;
                if (!reader.TryReadContextReal(3, out float lim)) return false;
                eventValues = BacnetNotificationParameters.CreateOutOfRange(exVal, flags, db, lim);
            }
            else if (choice == BacnetEventParameterChoice.ChangeOfState)
            {
                if (!reader.TryReadTag(out var tagState) || tagState.TagNumber != 0 || !tagState.IsOpeningTag) return false;
                if (!BacnetPropertyStatesCodec.TryDecode(ref reader, out var propState)) return false;
                if (!reader.TryReadClosingTag(0)) return false;

                if (!reader.TryReadContextBitString(1, out var flags)) return false;

                uint newStateVal = 0;
                if (propState.Choice == BacnetPropertyStatesChoice.BinaryValue)
                {
                    newStateVal = (uint)propState.RawUintValue;
                }
                else if (propState.Choice == BacnetPropertyStatesChoice.UnsignedValue)
                {
                    newStateVal = propState.RawUintValue;
                }
                eventValues = BacnetNotificationParameters.CreateChangeOfState(newStateVal, flags);
            }
            else if (choice == BacnetEventParameterChoice.BufferReady)
            {
                if (!reader.TryReadContextUnsigned(0, out ulong threshold)) return false;
                if (!reader.TryReadContextUnsigned(1, out ulong previousCount)) return false;
                eventValues = BacnetNotificationParameters.CreateBufferReady((uint)threshold, (uint)previousCount);
            }

            if (!reader.TryReadClosingTag(tagChoice.TagNumber)) return false;
            if (!reader.TryReadClosingTag(12)) return false;
        }

        return true;
    }
}
