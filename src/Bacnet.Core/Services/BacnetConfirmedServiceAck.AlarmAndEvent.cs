using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceAck
{
    public sealed class GetAlarmSummary : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.GetAlarmSummary;

        public readonly struct AlarmSummary
        {
            public BacnetObjectId ObjectIdentifier { get; }
            public BacnetEventState AlarmState { get; }
            public BacnetEventTransitionBits AcknowledgedTransitions { get; }

            public AlarmSummary(BacnetObjectId objectIdentifier, BacnetEventState alarmState, BacnetEventTransitionBits acknowledgedTransitions)
            {
                ObjectIdentifier = objectIdentifier;
                AlarmState = alarmState;
                AcknowledgedTransitions = acknowledgedTransitions;
            }
        }

        public ReadOnlyMemory<AlarmSummary> Summaries { get; }

        public GetAlarmSummary(AlarmSummary[] summaries)
        {
            Summaries = summaries;
        }
    }

    public sealed class GetEnrollmentSummary : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.GetEnrollmentSummary;

        public readonly struct EnrollmentSummary
        {
            public BacnetObjectId ObjectIdentifier { get; }
            public BacnetEventType EventType { get; }
            public BacnetEventState EventState { get; }
            public byte Priority { get; }
            public uint? NotificationClass { get; }

            public EnrollmentSummary(BacnetObjectId objectIdentifier, BacnetEventType eventType, BacnetEventState eventState, byte priority, uint? notificationClass = null)
            {
                ObjectIdentifier = objectIdentifier;
                EventType = eventType;
                EventState = eventState;
                Priority = priority;
                NotificationClass = notificationClass;
            }
        }

        public ReadOnlyMemory<EnrollmentSummary> Summaries { get; }

        public GetEnrollmentSummary(EnrollmentSummary[] summaries)
        {
            Summaries = summaries;
        }
    }

    public sealed class GetEventInformation : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.GetEventInformation;

        public readonly struct EventSummary
        {
            public BacnetObjectId ObjectIdentifier { get; }
            public BacnetEventState EventState { get; }
            public BacnetEventTransitionBits AcknowledgedTransitions { get; }
            // Sequence size (3)
            public ReadOnlyMemory<BacnetTimeStamp> EventTimestamps { get; }
            public BacnetNotifyType NotifyType { get; }
            public BacnetEventTransitionBits EventEnable { get; }
            // Sequence size (3)
            public ReadOnlyMemory<uint> EventPriorities { get; }

            public EventSummary(
                BacnetObjectId objectIdentifier,
                BacnetEventState eventState,
                BacnetEventTransitionBits acknowledgedTransitions,
                BacnetTimeStamp[] eventTimestamps,
                BacnetNotifyType notifyType,
                BacnetEventTransitionBits eventEnable,
                uint[] eventPriorities)
            {
                if (eventTimestamps.Length != 3) throw new ArgumentException("EventTimestamps array must have exactly length 3.");
                if (eventPriorities.Length != 3) throw new ArgumentException("EventPriorities array must have exactly length 3.");

                ObjectIdentifier = objectIdentifier;
                EventState = eventState;
                AcknowledgedTransitions = acknowledgedTransitions;
                EventTimestamps = eventTimestamps;
                NotifyType = notifyType;
                EventEnable = eventEnable;
                EventPriorities = eventPriorities;
            }
        }

        public ReadOnlyMemory<EventSummary> ListOfEventSummaries { get; }
        public bool MoreEvents { get; }

        public GetEventInformation(EventSummary[] listOfEventSummaries, bool moreEvents)
        {
            ListOfEventSummaries = listOfEventSummaries;
            MoreEvents = moreEvents;
        }
    }
}
