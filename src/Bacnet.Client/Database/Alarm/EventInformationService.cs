using System.Collections.Generic;
using System.Linq;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Alarm;

public static class EventInformationService
{
    public static BacnetConfirmedServiceAck.GetEventInformation Build(
        BacnetObjectDatabase database,
        BacnetConfirmedServiceRequest.GetEventInformation request,
        int pageSize = AlarmEventObjectHelper.DefaultPageSize)
    {
        var eligible = database.GetAllObjects()
            .Where(AlarmEventObjectHelper.HasEventReportingEnabled)
            .OrderBy(o => o.ObjectId.Type)
            .ThenBy(o => o.ObjectId.Instance)
            .ToList();

        if (request.LastReceivedObjectIdentifier.HasValue)
        {
            eligible = eligible
                .Where(o => AlarmEventObjectHelper.CompareObjectIds(o.ObjectId, request.LastReceivedObjectIdentifier.Value) > 0)
                .ToList();
        }

        var page = eligible.Take(pageSize).ToList();
        var summaries = page.Select(obj => new BacnetConfirmedServiceAck.GetEventInformation.EventSummary(
            obj.ObjectId,
            AlarmEventObjectHelper.GetEventState(obj),
            AlarmEventObjectHelper.GetAcknowledgedTransitions(obj),
            AlarmEventObjectHelper.GetEventTimestamps(obj),
            AlarmEventObjectHelper.GetNotifyType(obj),
            AlarmEventObjectHelper.GetEventEnable(obj),
            AlarmEventObjectHelper.GetEventPriorities(obj, database))).ToArray();

        bool moreEvents = eligible.Count > pageSize;
        return new BacnetConfirmedServiceAck.GetEventInformation(summaries, moreEvents);
    }
}
