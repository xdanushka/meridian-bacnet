using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceRequest
{
    public sealed class AcknowledgeAlarm : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.AcknowledgeAlarm;

        public uint AcknowledgingProcessIdentifier { get; }
        public BacnetObjectId EventObjectIdentifier { get; }
        public BacnetEventState EventStateAcknowledged { get; }
        public BacnetTimeStamp Timestamp { get; }
        public string AcknowledgmentSource { get; }
        public BacnetTimeStamp TimeOfAcknowledgment { get; }

        public AcknowledgeAlarm(
            uint acknowledgingProcessIdentifier,
            BacnetObjectId eventObjectIdentifier,
            BacnetEventState eventStateAcknowledged,
            BacnetTimeStamp timestamp,
            string acknowledgmentSource,
            BacnetTimeStamp timeOfAcknowledgment)
        {
            AcknowledgingProcessIdentifier = acknowledgingProcessIdentifier;
            EventObjectIdentifier = eventObjectIdentifier;
            EventStateAcknowledged = eventStateAcknowledged;
            Timestamp = timestamp;
            AcknowledgmentSource = acknowledgmentSource;
            TimeOfAcknowledgment = timeOfAcknowledgment;
        }
    }

    public sealed class GetAlarmSummary : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.GetAlarmSummary;
    }

    public sealed class GetEnrollmentSummary : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.GetEnrollmentSummary;

        public enum AcknowledgmentFilterType : byte { All = 0, Acked = 1, NotAcked = 2 }
        public enum EventStateFilterType : byte { Offnormal = 0, Fault = 1, Normal = 2, All = 3, Active = 4 }

        public AcknowledgmentFilterType AcknowledgmentFilter { get; }
        public BacnetRecipientProcess? EnrollmentFilter { get; }
        public EventStateFilterType? EventStateFilter { get; }
        public BacnetEventType? EventTypeFilter { get; }
        public (byte MinPriority, byte MaxPriority)? PriorityFilter { get; }
        public uint? NotificationClassFilter { get; }

        public GetEnrollmentSummary(
            AcknowledgmentFilterType acknowledgmentFilter,
            BacnetRecipientProcess? enrollmentFilter = null,
            EventStateFilterType? eventStateFilter = null,
            BacnetEventType? eventTypeFilter = null,
            (byte MinPriority, byte MaxPriority)? priorityFilter = null,
            uint? notificationClassFilter = null)
        {
            AcknowledgmentFilter = acknowledgmentFilter;
            EnrollmentFilter = enrollmentFilter;
            EventStateFilter = eventStateFilter;
            EventTypeFilter = eventTypeFilter;
            PriorityFilter = priorityFilter;
            NotificationClassFilter = notificationClassFilter;
        }
    }

    public sealed class GetEventInformation : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.GetEventInformation;

        public BacnetObjectId? LastReceivedObjectIdentifier { get; }

        public GetEventInformation(BacnetObjectId? lastReceivedObjectIdentifier = null)
        {
            LastReceivedObjectIdentifier = lastReceivedObjectIdentifier;
        }
    }

    public sealed class LifeSafetyOperation : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.LifeSafetyOperation;

        public uint RequestingProcessIdentifier { get; }
        public string RequestingSource { get; }
        public BacnetLifeSafetyOperation Request { get; }
        public BacnetObjectId? ObjectIdentifier { get; }

        public LifeSafetyOperation(uint requestingProcessIdentifier, string requestingSource, BacnetLifeSafetyOperation request, BacnetObjectId? objectIdentifier = null)
        {
            RequestingProcessIdentifier = requestingProcessIdentifier;
            RequestingSource = requestingSource;
            Request = request;
            ObjectIdentifier = objectIdentifier;
        }
    }

    public sealed class ConfirmedCovNotification : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ConfirmedCovNotification;

        public uint SubscriberProcessIdentifier { get; }
        public BacnetObjectId InitiatingDeviceIdentifier { get; }
        public BacnetObjectId MonitoredObjectIdentifier { get; }
        public uint TimeRemaining { get; }
        public ReadOnlyMemory<BacnetPropertyValue> ListOfValues { get; }

        public ConfirmedCovNotification(
            uint subscriberProcessIdentifier,
            BacnetObjectId initiatingDeviceIdentifier,
            BacnetObjectId monitoredObjectIdentifier,
            uint timeRemaining,
            BacnetPropertyValue[] listOfValues)
        {
            SubscriberProcessIdentifier = subscriberProcessIdentifier;
            InitiatingDeviceIdentifier = initiatingDeviceIdentifier;
            MonitoredObjectIdentifier = monitoredObjectIdentifier;
            TimeRemaining = timeRemaining;
            ListOfValues = listOfValues;
        }
    }

    public sealed class SubscribeCov : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.SubscribeCov;

        public uint SubscriberProcessIdentifier { get; }
        public BacnetObjectId MonitoredObjectIdentifier { get; }
        public bool? IssueConfirmedNotifications { get; }
        public uint? Lifetime { get; }

        public SubscribeCov(uint subscriberProcessIdentifier, BacnetObjectId monitoredObjectIdentifier, bool? issueConfirmedNotifications = null, uint? lifetime = null)
        {
            SubscriberProcessIdentifier = subscriberProcessIdentifier;
            MonitoredObjectIdentifier = monitoredObjectIdentifier;
            IssueConfirmedNotifications = issueConfirmedNotifications;
            Lifetime = lifetime;
        }
    }

    public sealed class SubscribeCovProperty : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.SubscribeCovProperty;

        public uint SubscriberProcessIdentifier { get; }
        public BacnetObjectId MonitoredObjectIdentifier { get; }
        public bool? IssueConfirmedNotifications { get; }
        public uint? Lifetime { get; }
        public BacnetPropertyReference MonitoredPropertyIdentifier { get; }
        public float? CovIncrement { get; }

        public SubscribeCovProperty(uint subscriberProcessIdentifier, BacnetObjectId monitoredObjectIdentifier, BacnetPropertyReference monitoredPropertyIdentifier, bool? issueConfirmedNotifications = null, uint? lifetime = null, float? covIncrement = null)
        {
            SubscriberProcessIdentifier = subscriberProcessIdentifier;
            MonitoredObjectIdentifier = monitoredObjectIdentifier;
            MonitoredPropertyIdentifier = monitoredPropertyIdentifier;
            IssueConfirmedNotifications = issueConfirmedNotifications;
            Lifetime = lifetime;
            CovIncrement = covIncrement;
        }
    }

    public sealed class SubscribeCovPropertyMultiple : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.SubscribeCovPropertyMultiple;

        public readonly struct CovReference
        {
            public BacnetPropertyReference MonitoredProperty { get; }
            public float? CovIncrement { get; }
            public bool Timestamped { get; }
            public CovReference(BacnetPropertyReference monitoredProperty, float? covIncrement, bool timestamped)
            { MonitoredProperty = monitoredProperty; CovIncrement = covIncrement; Timestamped = timestamped; }
        }

        public readonly struct CovSubscriptionSpecification
        {
            public BacnetObjectId MonitoredObjectIdentifier { get; }
            public ReadOnlyMemory<CovReference> ListOfCovReferences { get; }
            public CovSubscriptionSpecification(BacnetObjectId monitoredObjectIdentifier, CovReference[] listOfCovReferences)
            { MonitoredObjectIdentifier = monitoredObjectIdentifier; ListOfCovReferences = listOfCovReferences; }
        }

        public uint SubscriberProcessIdentifier { get; }
        public bool IssueConfirmedNotifications { get; }
        public uint? Lifetime { get; }
        public uint? MaxNotificationDelay { get; }
        public ReadOnlyMemory<CovSubscriptionSpecification> ListOfCovSubscriptionSpecifications { get; }

        public SubscribeCovPropertyMultiple(uint subscriberProcessIdentifier, bool issueConfirmedNotifications, CovSubscriptionSpecification[] listOfCovSubscriptionSpecifications, uint? lifetime = null, uint? maxNotificationDelay = null)
        {
            SubscriberProcessIdentifier = subscriberProcessIdentifier;
            IssueConfirmedNotifications = issueConfirmedNotifications;
            ListOfCovSubscriptionSpecifications = listOfCovSubscriptionSpecifications;
            Lifetime = lifetime;
            MaxNotificationDelay = maxNotificationDelay;
        }
    }

    public sealed class ConfirmedAuditNotification : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ConfirmedAuditNotification;

        public ReadOnlyMemory<BacnetAuditNotification> Notifications { get; }

        public ConfirmedAuditNotification(BacnetAuditNotification[] notifications)
        {
            Notifications = notifications;
        }
    }

    public sealed class ConfirmedEventNotification : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ConfirmedEventNotification;

        public uint ProcessIdentifier { get; }
        public BacnetObjectId InitiatingDeviceIdentifier { get; }
        public BacnetObjectId EventObjectIdentifier { get; }
        public BacnetTimeStamp Timestamp { get; }
        public uint NotificationClass { get; }
        public byte Priority { get; }
        public BacnetEventType EventType { get; }
        public string? MessageText { get; }
        public BacnetNotifyType NotifyType { get; }
        public bool? AckRequired { get; }
        public BacnetEventState? FromState { get; }
        public BacnetEventState ToState { get; }
        public BacnetNotificationParameters? EventValues { get; }

        public ConfirmedEventNotification(
            uint processIdentifier,
            BacnetObjectId initiatingDeviceIdentifier,
            BacnetObjectId eventObjectIdentifier,
            BacnetTimeStamp timestamp,
            uint notificationClass,
            byte priority,
            BacnetEventType eventType,
            BacnetNotifyType notifyType,
            BacnetEventState toState,
            string? messageText = null,
            bool? ackRequired = null,
            BacnetEventState? fromState = null,
            BacnetNotificationParameters? eventValues = null)
        {
            ProcessIdentifier = processIdentifier;
            InitiatingDeviceIdentifier = initiatingDeviceIdentifier;
            EventObjectIdentifier = eventObjectIdentifier;
            Timestamp = timestamp;
            NotificationClass = notificationClass;
            Priority = priority;
            EventType = eventType;
            MessageText = messageText;
            NotifyType = notifyType;
            AckRequired = ackRequired;
            FromState = fromState;
            ToState = toState;
            EventValues = eventValues;
        }
    }
}

