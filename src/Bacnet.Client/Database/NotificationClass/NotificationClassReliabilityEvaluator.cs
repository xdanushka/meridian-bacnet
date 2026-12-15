using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.NotificationClass;

internal static class NotificationClassReliabilityEvaluator
{
    public static BacnetReliability Evaluate(
        NotificationClassObject owner,
        BacnetObjectDatabase database,
        BacnetObjectId deviceId)
    {
        if (!database.NotificationClassSupportsIntrinsicReporting)
            return BacnetReliability.NoFaultDetected;

        var inhibit = owner.GetProperty<ReliabilityEvaluationInhibitProperty>();
        if (inhibit?.Value == true)
            return BacnetReliability.NoFaultDetected;

        var recipientList = owner.GetProperty<RecipientListProperty>()?.Value;
        if (NotificationClassRecipientListValidator.HasStructuralFault(recipientList))
            return BacnetReliability.ConfigurationError;

        var priorityProp = owner.GetProperty<NCPriorityProperty>();
        if (priorityProp?.Value != null)
        {
            foreach (var priority in priorityProp.Value)
            {
                if (priority > NotificationClassPriorityValidator.MaxPriority)
                    return BacnetReliability.ConfigurationError;
            }
        }

        if (database.NotificationClassRecipientListMode ==
            NotificationClassRecipientListMode.ReadOnlyWithForwarders &&
            !database.HasLocalNotificationForwarder)
        {
            return BacnetReliability.ConfigurationError;
        }

        return BacnetReliability.NoFaultDetected;
    }
}
