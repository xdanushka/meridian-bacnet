using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.Alarm;

public readonly struct AlarmServiceError
{
    public BacnetErrorClass ErrorClass { get; init; }
    public BacnetErrorCode ErrorCode { get; init; }

    public static AlarmServiceError UnknownObject =>
        new() { ErrorClass = BacnetErrorClass.Object, ErrorCode = BacnetErrorCode.UnknownObject };

    public static AlarmServiceError UnknownProperty =>
        new() { ErrorClass = BacnetErrorClass.Object, ErrorCode = BacnetErrorCode.UnknownProperty };
}

public static class AlarmAcknowledgmentService
{
    public static bool TryAcknowledge(
        BacnetObjectDatabase database,
        BacnetConfirmedServiceRequest.AcknowledgeAlarm request,
        out AlarmServiceError? error)
    {
        error = null;
        var obj = database.GetObject(request.EventObjectIdentifier);
        if (obj == null)
        {
            error = AlarmServiceError.UnknownObject;
            return false;
        }

        if (!AlarmEventObjectHelper.HasEventReportingEnabled(obj))
        {
            error = AlarmServiceError.UnknownProperty;
            return false;
        }

        if (obj.GetProperty<AckedTransitionsProperty>() is not { } acked)
        {
            error = AlarmServiceError.UnknownProperty;
            return false;
        }

        int slot = NotificationClassTransitionMapper.GetTransitionSlot(request.EventStateAcknowledged);
        acked.SetAcknowledged(slot);
        obj.SetProperty(BacnetPropertyIdentifier.AckedTransitions, acked.GetValue());
        return true;
    }
}
