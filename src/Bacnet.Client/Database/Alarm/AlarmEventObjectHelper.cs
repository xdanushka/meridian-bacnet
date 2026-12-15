using System;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Alarm;

internal static class AlarmEventObjectHelper
{
    public const int DefaultPageSize = 25;

    public static bool HasEventReportingEnabled(BacnetObjectBase obj)
    {
        var raw = obj.GetPropertyValue(BacnetPropertyIdentifier.EventDetectionEnable)?.RawValue;
        return raw is true;
    }

    public static bool TryGetAckedTransitions(BacnetObjectBase obj, out AckedTransitionsProperty? acked)
    {
        acked = obj.GetProperty<AckedTransitionsProperty>();
        return acked != null;
    }

    public static BacnetEventState GetEventState(BacnetObjectBase obj)
    {
        var raw = obj.GetPropertyValue(BacnetPropertyIdentifier.EventState)?.RawValue;
        return raw is uint u ? (BacnetEventState)u : BacnetEventState.Normal;
    }

    public static BacnetEventTransitionBits GetAcknowledgedTransitions(BacnetObjectBase obj)
    {
        if (obj.GetProperty<AckedTransitionsProperty>() is not { } acked)
            return BacnetEventTransitionBits.ToOffnormal | BacnetEventTransitionBits.ToFault | BacnetEventTransitionBits.ToNormal;

        BacnetEventTransitionBits bits = BacnetEventTransitionBits.None;
        if (acked.OffNormalAcked) bits |= BacnetEventTransitionBits.ToOffnormal;
        if (acked.FaultAcked) bits |= BacnetEventTransitionBits.ToFault;
        if (acked.NormalAcked) bits |= BacnetEventTransitionBits.ToNormal;
        return bits;
    }

    public static BacnetEventTransitionBits GetEventEnable(BacnetObjectBase obj)
    {
        if (obj.GetProperty<EventEnableProperty>() is not { } eventEnable)
            return BacnetEventTransitionBits.ToOffnormal | BacnetEventTransitionBits.ToFault | BacnetEventTransitionBits.ToNormal;

        var value = eventEnable.GetValue().RawValue as BacnetBitString? ?? default;
        BacnetEventTransitionBits bits = BacnetEventTransitionBits.None;
        if (value.BitCount > 0 && value[0]) bits |= BacnetEventTransitionBits.ToOffnormal;
        if (value.BitCount > 1 && value[1]) bits |= BacnetEventTransitionBits.ToFault;
        if (value.BitCount > 2 && value[2]) bits |= BacnetEventTransitionBits.ToNormal;
        return bits;
    }

    public static BacnetNotifyType GetNotifyType(BacnetObjectBase obj)
    {
        if (obj.GetProperty<NotifyTypeProperty>() is { } notifyType)
            return notifyType.Value;

        return BacnetNotifyType.Alarm;
    }

    public static BacnetTimeStamp[] GetEventTimestamps(BacnetObjectBase obj)
    {
        var timestamps = new BacnetTimeStamp[3];
        if (obj.GetProperty<EventTimeStampsProperty>() is not { } eventTimestamps)
            return timestamps;

        for (int i = 0; i < 3; i++)
        {
            var dateTime = eventTimestamps.Value[i];
            timestamps[i] = new BacnetTimeStamp(dateTime);
        }

        return timestamps;
    }

    public static uint[] GetEventPriorities(BacnetObjectBase obj, BacnetObjectDatabase database)
    {
        var priorities = new uint[] { 255, 255, 255 };
        if (!TryGetNotificationClass(obj, database, out var notificationClass))
            return priorities;

        var priorityProp = notificationClass.GetProperty(BacnetPropertyIdentifier.Priority);
        if (priorityProp?.GetValue().RawValue is uint[] configured && configured.Length >= 3)
        {
            priorities[0] = configured[0];
            priorities[1] = configured[1];
            priorities[2] = configured[2];
        }

        return priorities;
    }

    public static bool TryGetNotificationClass(BacnetObjectBase obj, BacnetObjectDatabase database, out NotificationClassObject notificationClass)
    {
        notificationClass = null!;
        var ncRef = obj.GetPropertyValue(BacnetPropertyIdentifier.NotificationClass)?.RawValue;
        uint ncInstance = ncRef is uint u ? u : 1;
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, ncInstance);
        if (database.GetObject(ncId) is NotificationClassObject nc)
        {
            notificationClass = nc;
            return true;
        }

        return false;
    }

    public static int CompareObjectIds(BacnetObjectId left, BacnetObjectId right)
    {
        int typeCompare = ((int)left.Type).CompareTo((int)right.Type);
        return typeCompare != 0 ? typeCompare : left.Instance.CompareTo(right.Instance);
    }

    public static bool IsTransitionAcknowledged(BacnetObjectBase obj, int transitionSlot)
    {
        if (obj.GetProperty<AckedTransitionsProperty>() is not { } acked)
            return true;

        return transitionSlot switch
        {
            0 => acked.OffNormalAcked,
            1 => acked.FaultAcked,
            2 => acked.NormalAcked,
            _ => true
        };
    }

    public static bool MatchesAcknowledgmentFilter(
        BacnetConfirmedServiceRequest.GetEnrollmentSummary.AcknowledgmentFilterType filter,
        BacnetObjectBase obj,
        BacnetEventState eventState)
    {
        if (filter == BacnetConfirmedServiceRequest.GetEnrollmentSummary.AcknowledgmentFilterType.All)
            return true;

        int slot = NotificationClassTransitionMapper.GetTransitionSlot(eventState);
        bool acknowledged = IsTransitionAcknowledged(obj, slot);
        return filter == BacnetConfirmedServiceRequest.GetEnrollmentSummary.AcknowledgmentFilterType.Acked
            ? acknowledged
            : !acknowledged;
    }
}
