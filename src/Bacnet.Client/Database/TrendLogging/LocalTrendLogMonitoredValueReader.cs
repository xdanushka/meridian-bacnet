using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Reads monitored properties from the local object database.
/// </summary>
public sealed class LocalTrendLogMonitoredValueReader : ITrendLogMonitoredValueReader
{
    private readonly BacnetObjectDatabase _database;

    public LocalTrendLogMonitoredValueReader(BacnetObjectDatabase database)
    {
        _database = database;
    }

    public TrendLogAcquisitionResult Read(BacnetDeviceObjectPropertyReference reference)
    {
        var targetObj = _database.GetObject(reference.ObjectIdentifier);
        if (targetObj == null)
        {
            return TrendLogAcquisitionResult.FromFailure(
                new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject));
        }

        var val = targetObj.GetPropertyValue(reference.PropertyIdentifier);
        if (val == null)
        {
            return TrendLogAcquisitionResult.FromFailure(
                new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty));
        }

        var statusFlags = new BacnetBitString();
        var sfProp = targetObj.GetProperty(BacnetPropertyIdentifier.StatusFlags);
        if (sfProp?.GetValue().RawValue is BacnetBitString targetSf)
            statusFlags = targetSf;

        return TrendLogAcquisitionResult.FromValue(val.Value, statusFlags);
    }
}
