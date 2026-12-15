using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetUnconfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [2] unconfirmed-cov-notification
    // ==========================================================================

    public sealed class UnconfirmedCovNotification : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedCovNotification;

        public uint SubscriberProcessIdentifier { get; }
        public BacnetObjectId InitiatingDeviceIdentifier { get; }
        public BacnetObjectId MonitoredObjectIdentifier { get; }
        public uint TimeRemaining { get; }
        public ReadOnlyMemory<BacnetPropertyValue> ListOfValues { get; }

        public UnconfirmedCovNotification(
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

    // ==========================================================================
    // CHOICE [11] unconfirmed-cov-notification-multiple
    // ==========================================================================

    public sealed class UnconfirmedCovNotificationMultiple : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedCovNotificationMultiple;

        public readonly struct CovNotificationValue
        {
            public BacnetPropertyIdentifier PropertyIdentifier { get; }
            public uint? PropertyArrayIndex { get; }
            public BacnetValue PropertyValue { get; }
            public BacnetTime? TimeOfChange { get; }

            public CovNotificationValue(BacnetPropertyIdentifier propertyIdentifier, BacnetValue propertyValue, uint? propertyArrayIndex = null, BacnetTime? timeOfChange = null)
            {
                PropertyIdentifier = propertyIdentifier;
                PropertyValue = propertyValue;
                PropertyArrayIndex = propertyArrayIndex;
                TimeOfChange = timeOfChange;
            }
        }

        public readonly struct CovNotification
        {
            public BacnetObjectId MonitoredObjectIdentifier { get; }
            public ReadOnlyMemory<CovNotificationValue> ListOfValues { get; }

            public CovNotification(BacnetObjectId monitoredObjectIdentifier, CovNotificationValue[] listOfValues)
            {
                MonitoredObjectIdentifier = monitoredObjectIdentifier;
                ListOfValues = listOfValues;
            }
        }

        public uint SubscriberProcessIdentifier { get; }
        public BacnetObjectId InitiatingDeviceIdentifier { get; }
        public uint TimeRemaining { get; }
        public BacnetDateTime? Timestamp { get; }
        public ReadOnlyMemory<CovNotification> ListOfCovNotifications { get; }

        public UnconfirmedCovNotificationMultiple(
            uint subscriberProcessIdentifier,
            BacnetObjectId initiatingDeviceIdentifier,
            uint timeRemaining,
            CovNotification[] listOfCovNotifications,
            BacnetDateTime? timestamp = null)
        {
            SubscriberProcessIdentifier = subscriberProcessIdentifier;
            InitiatingDeviceIdentifier = initiatingDeviceIdentifier;
            TimeRemaining = timeRemaining;
            ListOfCovNotifications = listOfCovNotifications;
            Timestamp = timestamp;
        }
    }

    // ==========================================================================
    // CHOICE [3] unconfirmed-event-notification
    // ==========================================================================

    public sealed class UnconfirmedEventNotification : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedEventNotification;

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

        public UnconfirmedEventNotification(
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

    // ==========================================================================
    // CHOICE [12] unconfirmed-audit-notification
    // ==========================================================================

    public sealed class UnconfirmedAuditNotification : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedAuditNotification;

        public ReadOnlyMemory<BacnetAuditNotification> Notifications { get; }

        public UnconfirmedAuditNotification(BacnetAuditNotification[] notifications)
        {
            Notifications = notifications;
        }
    }
}
