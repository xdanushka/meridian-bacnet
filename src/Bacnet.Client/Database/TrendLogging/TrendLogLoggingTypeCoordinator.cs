using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Encodes Logging_Type / Log_Interval coupling rules from ASHRAE 135-2020.
/// </summary>
public static class TrendLogLoggingTypeCoordinator
{
    public static bool IsLogIntervalWritable(BacnetLoggingType loggingType) =>
        loggingType is BacnetLoggingType.Polled or BacnetLoggingType.Cov;

    public static (BacnetLoggingType LoggingType, uint LogInterval) ApplyLogIntervalWrite(
        BacnetLoggingType currentLoggingType,
        uint newInterval)
    {
        if (currentLoggingType == BacnetLoggingType.Polled && newInterval == 0)
            return (BacnetLoggingType.Cov, 0);

        if (currentLoggingType == BacnetLoggingType.Cov && newInterval != 0)
            return (BacnetLoggingType.Polled, newInterval);

        return (currentLoggingType, newInterval);
    }

    public static uint ApplyLoggingTypeWrite(BacnetLoggingType newLoggingType, uint currentInterval)
    {
        return newLoggingType switch
        {
            BacnetLoggingType.Polled when currentInterval == 0 => TrendLogConstants.DefaultPolledIntervalHundredths,
            BacnetLoggingType.Cov or BacnetLoggingType.Triggered => 0,
            _ => currentInterval
        };
    }

    public static bool IsSupportedLoggingType(BacnetLoggingType loggingType) =>
        loggingType is BacnetLoggingType.Polled
            or BacnetLoggingType.Cov
            or BacnetLoggingType.Triggered;

    public static bool UsesPolling(BacnetLoggingType loggingType, uint logInterval) =>
        loggingType == BacnetLoggingType.Polled && logInterval != 0;

    public static bool UsesCov(BacnetLoggingType loggingType, uint logInterval) =>
        loggingType == BacnetLoggingType.Cov || (loggingType == BacnetLoggingType.Polled && logInterval == 0);
}
