using Bacnet.Client.Database.EventEnrollment;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.NotificationClass;

internal readonly struct NotificationClassEventContext
{
    public BacnetEventType EventType { get; init; }
    public BacnetNotificationParameters? EventValues { get; init; }
    public string? MessageText { get; init; }
    public byte Priority { get; init; }
    public bool AckRequired { get; init; }
    public int TransitionSlot { get; init; }
}

internal static class NotificationClassEventContextBuilder
{
    public static NotificationClassEventContext Build(
        BacnetObjectBase source,
        NotificationClassObject notificationClass,
        BacnetEventState toState,
        BacnetObjectDatabase database)
    {
        int transitionSlot = NotificationClassTransitionMapper.GetTransitionSlot(toState);
        byte priority = ReadPriority(notificationClass, transitionSlot);
        bool ackRequired = ReadAckRequired(notificationClass, transitionSlot);
        string? messageText = ReadMessageText(source, transitionSlot);

        return new NotificationClassEventContext
        {
            TransitionSlot = transitionSlot,
            Priority = priority,
            AckRequired = ackRequired,
            MessageText = messageText,
            EventType = ResolveEventType(source),
            EventValues = BuildEventValues(source, toState, database)
        };
    }

    public static NotificationClassEventContext BuildBufferReady(
        BacnetObjectBase source,
        NotificationClassObject notificationClass,
        uint notificationThreshold,
        uint previousNotificationCount)
    {
        const int transitionSlot = 0;
        return new NotificationClassEventContext
        {
            TransitionSlot = transitionSlot,
            Priority = ReadPriority(notificationClass, transitionSlot),
            AckRequired = ReadAckRequired(notificationClass, transitionSlot),
            MessageText = ReadMessageText(source, transitionSlot),
            EventType = BacnetEventType.BufferReady,
            EventValues = BacnetNotificationParameters.CreateBufferReady(
                notificationThreshold,
                previousNotificationCount)
        };
    }

    private static byte ReadPriority(NotificationClassObject notificationClass, int transitionSlot)
    {
        var priorityProp = notificationClass.GetProperty(BacnetPropertyIdentifier.Priority);
        if (priorityProp?.GetValue().RawValue is uint[] priorities && priorities.Length > transitionSlot)
            return (byte)priorities[transitionSlot];

        return 255;
    }

    private static bool ReadAckRequired(NotificationClassObject notificationClass, int transitionSlot)
    {
        var ackProp = notificationClass.GetProperty(BacnetPropertyIdentifier.AckRequired);
        if (ackProp?.GetValue().RawValue is BacnetBitString ackBits && ackBits.BitCount > transitionSlot)
            return ackBits[transitionSlot];

        return false;
    }

    private static string? ReadMessageText(BacnetObjectBase source, int transitionSlot)
    {
        if (source.GetProperty(BacnetPropertyIdentifier.EventMessageTextsConfig) is EventMessageTextsConfigProperty config)
        {
            var name = source.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)?.RawValue as string ?? string.Empty;
            var configured = config.FormatMessage(transitionSlot, name);
            if (!string.IsNullOrEmpty(configured))
                return configured;
        }

        var msgProp = source.GetProperty(BacnetPropertyIdentifier.EventMessageTexts);
        if (msgProp?.GetValue().RawValue is string[] msgs && msgs.Length > transitionSlot)
        {
            var stored = msgs[transitionSlot];
            return string.IsNullOrEmpty(stored) ? null : stored;
        }

        return null;
    }

    private static BacnetEventType ResolveEventType(BacnetObjectBase source)
    {
        if (source.ObjectId.Type == BacnetObjectType.EventEnrollment)
            return ReadEventType(source);

        return source.ObjectId.Type switch
        {
            BacnetObjectType.BinaryInput or BacnetObjectType.BinaryOutput or BacnetObjectType.BinaryValue or
            BacnetObjectType.MultiStateInput or BacnetObjectType.MultiStateOutput or BacnetObjectType.MultiStateValue
                => BacnetEventType.ChangeOfState,
            _ => BacnetEventType.OutOfRange
        };
    }

    private static BacnetEventType ReadEventType(BacnetObjectBase source)
    {
        var raw = source.GetProperty(BacnetPropertyIdentifier.EventType)?.GetValue().RawValue;
        return raw is uint u ? (BacnetEventType)u : BacnetEventType.None;
    }

    private static BacnetNotificationParameters? BuildEventValues(
        BacnetObjectBase source,
        BacnetEventState toState,
        BacnetObjectDatabase database)
    {
        if (toState == BacnetEventState.Normal)
            return null;

        if (source.ObjectId.Type == BacnetObjectType.EventEnrollment)
            return BuildEventEnrollmentEventValues(source, database);

        var sfProp = source.GetProperty(BacnetPropertyIdentifier.StatusFlags);
        var sf = sfProp?.GetValue().RawValue is BacnetBitString bs ? bs : default;

        if (source.ObjectId.Type is BacnetObjectType.AnalogInput or BacnetObjectType.AnalogOutput
            or BacnetObjectType.AnalogValue)
        {
            float pv = 0f;
            var pvProp = source.GetProperty(BacnetPropertyIdentifier.PresentValue);
            if (pvProp != null) pv = System.Convert.ToSingle(pvProp.GetValue().RawValue);

            float db = 0f;
            var dbProp = source.GetProperty(BacnetPropertyIdentifier.Deadband);
            if (dbProp != null) db = System.Convert.ToSingle(dbProp.GetValue().RawValue);

            float lim = 0f;
            var limProp = toState == BacnetEventState.HighLimit
                ? source.GetProperty(BacnetPropertyIdentifier.HighLimit)
                : source.GetProperty(BacnetPropertyIdentifier.LowLimit);
            if (limProp != null) lim = System.Convert.ToSingle(limProp.GetValue().RawValue);

            return BacnetNotificationParameters.CreateOutOfRange(pv, sf, db, lim);
        }

        uint stateValue = 0;
        var presentValueProp = source.GetProperty(BacnetPropertyIdentifier.PresentValue);
        if (presentValueProp != null)
            stateValue = System.Convert.ToUInt32(presentValueProp.GetValue().RawValue);

        return BacnetNotificationParameters.CreateChangeOfState(stateValue, sf);
    }

    private static BacnetNotificationParameters? BuildEventEnrollmentEventValues(
        BacnetObjectBase source,
        BacnetObjectDatabase database)
    {
        var eventType = ReadEventType(source);
        if (eventType == BacnetEventType.None)
            return null;

        if (source.GetProperty(BacnetPropertyIdentifier.EventParameters)?.GetValue().RawValue is not BacnetEventParameter eventParameters)
            return null;

        if (source.GetProperty(BacnetPropertyIdentifier.ObjectPropertyReference)?.GetValue().RawValue
            is not BacnetDeviceObjectPropertyReference monitoredReference)
            return null;

        var reader = new EventEnrollmentMonitoredValueReader(database);
        if (!reader.TryRead(
                monitoredReference,
                eventType,
                eventParameters,
                faultParameters: null,
                database.EventEnrollmentReferencesLocalOnly,
                out var context,
                out _))
            return null;

        var statusFlags = ReadMonitoredStatusFlags(context);

        return eventType switch
        {
            BacnetEventType.OutOfRange or BacnetEventType.DoubleOutOfRange
                or BacnetEventType.SignedOutOfRange or BacnetEventType.UnsignedOutOfRange
                when eventParameters is BacnetEventParameter.OutOfRange
                    or BacnetEventParameter.DoubleOutOfRange
                    or BacnetEventParameter.SignedOutOfRange
                    or BacnetEventParameter.UnsignedOutOfRange =>
                BuildOutOfRangeNotification(context, GetRangeLimits(eventParameters), statusFlags),

            BacnetEventType.UnsignedRange when eventParameters is BacnetEventParameter.UnsignedRange ur =>
                BuildOutOfRangeNotification(
                    context,
                    ((float)ur.LowLimit, (float)ur.HighLimit, 0f),
                    statusFlags),

            BacnetEventType.FloatingLimit when eventParameters is BacnetEventParameter.FloatingLimit fl =>
                BuildFloatingLimitNotification(context, fl, statusFlags),

            BacnetEventType.ChangeOfState =>
                BuildChangeOfStateNotification(context, statusFlags),

            _ => null
        };
    }

    private static BacnetNotificationParameters? BuildOutOfRangeNotification(
        EventEnrollmentMonitoredContext context,
        (float Low, float High, float Deadband) limits,
        BacnetBitString statusFlags)
    {
        if (!EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var value))
            return null;

        float exceededLimit = value > limits.High ? limits.High : limits.Low;
        return BacnetNotificationParameters.CreateOutOfRange(
            (float)value,
            statusFlags,
            limits.Deadband,
            exceededLimit);
    }

    private static BacnetNotificationParameters? BuildFloatingLimitNotification(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.FloatingLimit parameters,
        BacnetBitString statusFlags)
    {
        if (!context.SetpointValue.HasValue ||
            !EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var value))
            return null;

        double setpoint = context.SetpointValue.Value;
        double lowLimit = setpoint - parameters.LowDiffLimit;
        double highLimit = setpoint + parameters.HighDiffLimit;
        float exceededLimit = value > highLimit ? (float)highLimit : (float)lowLimit;

        return BacnetNotificationParameters.CreateOutOfRange(
            (float)value,
            statusFlags,
            parameters.Deadband,
            exceededLimit);
    }

    private static BacnetNotificationParameters? BuildChangeOfStateNotification(
        EventEnrollmentMonitoredContext context,
        BacnetBitString statusFlags)
    {
        if (context.MonitoredValue.RawValue is uint u)
            return BacnetNotificationParameters.CreateChangeOfState(u, statusFlags);

        if (EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var value))
            return BacnetNotificationParameters.CreateChangeOfState((uint)value, statusFlags);

        if (context.MonitoredValue.RawValue is BacnetBinaryPV binaryPv)
            return BacnetNotificationParameters.CreateChangeOfState((uint)binaryPv, statusFlags);

        return null;
    }

    private static (float Low, float High, float Deadband) GetRangeLimits(BacnetEventParameter parameters) =>
        parameters switch
        {
            BacnetEventParameter.OutOfRange p => (p.LowLimit, p.HighLimit, p.Deadband),
            BacnetEventParameter.DoubleOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            BacnetEventParameter.SignedOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            BacnetEventParameter.UnsignedOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            _ => (0, 0, 0)
        };

    private static BacnetBitString ReadMonitoredStatusFlags(EventEnrollmentMonitoredContext context)
    {
        if (context.StatusFlags.HasValue)
            return context.StatusFlags.Value.ToBitString(4);

        return default;
    }
}
