using System.Collections.Generic;
using System.Linq;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Alarm;

public static class EnrollmentSummaryService
{
    public static BacnetConfirmedServiceAck.GetEnrollmentSummary Build(
        BacnetObjectDatabase database,
        BacnetConfirmedServiceRequest.GetEnrollmentSummary request)
    {
        var summaries = new List<BacnetConfirmedServiceAck.GetEnrollmentSummary.EnrollmentSummary>();

        foreach (var obj in database.GetAllObjects().OrderBy(o => o.ObjectId.Type).ThenBy(o => o.ObjectId.Instance))
        {
            if (obj.ObjectId.Type != BacnetObjectType.EventEnrollment)
                continue;

            if (!AlarmEventObjectHelper.HasEventReportingEnabled(obj))
                continue;

            var eventState = AlarmEventObjectHelper.GetEventState(obj);
            var eventTypeRaw = obj.GetPropertyValue(BacnetPropertyIdentifier.EventType)?.RawValue;
            var eventType = eventTypeRaw is uint u ? (BacnetEventType)u : BacnetEventType.None;

            if (!AlarmEventObjectHelper.MatchesAcknowledgmentFilter(request.AcknowledgmentFilter, obj, eventState))
                continue;

            if (request.EventStateFilter.HasValue &&
                !MatchesEventStateFilter(request.EventStateFilter.Value, eventState))
                continue;

            if (request.EventTypeFilter.HasValue && request.EventTypeFilter.Value != eventType)
                continue;

            uint? notificationClass = null;
            byte priority = 255;
            if (AlarmEventObjectHelper.TryGetNotificationClass(obj, database, out var nc))
            {
                notificationClass = nc.ObjectId.Instance;
                int slot = NotificationClassTransitionMapper.GetTransitionSlot(eventState);
                var priorityProp = nc.GetProperty(BacnetPropertyIdentifier.Priority);
                if (priorityProp?.GetValue().RawValue is uint[] priorities && priorities.Length > slot)
                    priority = (byte)priorities[slot];
            }

            if (request.PriorityFilter.HasValue &&
                (priority < request.PriorityFilter.Value.MinPriority ||
                 priority > request.PriorityFilter.Value.MaxPriority))
                continue;

            if (request.NotificationClassFilter.HasValue &&
                notificationClass != request.NotificationClassFilter.Value)
                continue;

            summaries.Add(new BacnetConfirmedServiceAck.GetEnrollmentSummary.EnrollmentSummary(
                obj.ObjectId,
                eventType,
                eventState,
                priority,
                notificationClass));
        }

        return new BacnetConfirmedServiceAck.GetEnrollmentSummary(summaries.ToArray());
    }

    private static bool MatchesEventStateFilter(
        BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType filter,
        BacnetEventState eventState)
    {
        return filter switch
        {
            BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType.All => true,
            BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType.Active =>
                eventState != BacnetEventState.Normal,
            BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType.Offnormal =>
                eventState is BacnetEventState.Offnormal or BacnetEventState.HighLimit or BacnetEventState.LowLimit,
            BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType.Fault =>
                eventState == BacnetEventState.Fault,
            BacnetConfirmedServiceRequest.GetEnrollmentSummary.EventStateFilterType.Normal =>
                eventState == BacnetEventState.Normal,
            _ => true
        };
    }
}
