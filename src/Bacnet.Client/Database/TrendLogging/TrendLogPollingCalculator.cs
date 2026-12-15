using System;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Computes clock-aligned poll timing for POLLED trend logging.
/// </summary>
public static class TrendLogPollingCalculator
{
    private const double TickToleranceSeconds = 0.5;

    public static bool ShouldPoll(
        DateTime deviceNow,
        DateTime? lastPollTime,
        uint logIntervalHundredths,
        bool alignIntervals,
        uint intervalOffsetHundredths)
    {
        if (logIntervalHundredths == 0)
            return false;

        double intervalSec = logIntervalHundredths / 100.0;
        if (intervalSec <= 0)
            return false;

        if (!alignIntervals)
        {
            if (lastPollTime == null)
                return false;

            return (deviceNow - lastPollTime.Value).TotalSeconds >= intervalSec;
        }

        double offsetSec = (intervalOffsetHundredths % logIntervalHundredths) / 100.0;
        if (!IsOnAlignedBoundary(deviceNow, intervalSec, offsetSec))
            return false;

        if (lastPollTime == null)
            return true;

        return (deviceNow - lastPollTime.Value).TotalSeconds >= intervalSec * 0.5;
    }

    public static bool IsOnAlignedBoundary(DateTime deviceNow, double intervalSec, double offsetSec)
    {
        double daySeconds = deviceNow.TimeOfDay.TotalSeconds;
        double adjusted = daySeconds - offsetSec;
        if (adjusted < 0)
            adjusted += 86400;

        double remainder = adjusted % intervalSec;
        return remainder < TickToleranceSeconds || remainder > intervalSec - TickToleranceSeconds;
    }
}
