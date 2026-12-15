using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Alarm;

public static class AlarmSummaryService
{
    public static BacnetConfirmedServiceAck.GetAlarmSummary BuildSummary(BacnetObjectDatabase database)
    {
        var summaries = new List<BacnetConfirmedServiceAck.GetAlarmSummary.AlarmSummary>();

        foreach (var obj in database.GetAllObjects().OrderBy(o => o.ObjectId.Type).ThenBy(o => o.ObjectId.Instance))
        {
            if (!AlarmEventObjectHelper.HasEventReportingEnabled(obj))
                continue;

            var eventState = AlarmEventObjectHelper.GetEventState(obj);
            if (eventState == BacnetEventState.Normal)
                continue;

            summaries.Add(new BacnetConfirmedServiceAck.GetAlarmSummary.AlarmSummary(
                obj.ObjectId,
                eventState,
                AlarmEventObjectHelper.GetAcknowledgedTransitions(obj)));
        }

        return new BacnetConfirmedServiceAck.GetAlarmSummary(summaries.ToArray());
    }
}
