using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Builds the listOfValues payload for COV notifications (Table 13-1 / 13-1a).
/// </summary>
public sealed class CovNotificationValuesBuilder
{
    public BacnetPropertyValue[] Build(BacnetObjectBase obj, BacnetPropertyIdentifier monitoredProperty)
    {
        var values = new List<BacnetPropertyValue>();

        var monitoredValue = obj.GetPropertyValue(monitoredProperty);
        if (monitoredValue.HasValue)
        {
            values.Add(new BacnetPropertyValue(
                new BacnetPropertyReference(monitoredProperty),
                new[] { monitoredValue.Value }));
        }

        var statusFlags = obj.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags);
        if (statusFlags.HasValue)
        {
            values.Add(new BacnetPropertyValue(
                new BacnetPropertyReference(BacnetPropertyIdentifier.StatusFlags),
                new[] { statusFlags.Value }));
        }

        return values.ToArray();
    }
}
