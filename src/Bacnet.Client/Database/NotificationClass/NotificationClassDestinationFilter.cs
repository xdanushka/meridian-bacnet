using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

public static class NotificationClassDestinationFilter
{
    /// <summary>
    /// Returns true when the destination should receive a notification for the given transition at the supplied time.
    /// Day/time bounds are inclusive per ASHRAE 135-2020 Clause 12.21.
    /// </summary>
    public static bool Matches(BacnetDestination destination, DateTime localNow, int transitionSlot)
    {
        int dayOfWeek = localNow.DayOfWeek == DayOfWeek.Sunday ? 6 : (int)localNow.DayOfWeek - 1;
        if (destination.ValidDays.BitCount > dayOfWeek && !destination.ValidDays[dayOfWeek])
            return false;

        if (destination.FromTime.Hour != 255 && destination.ToTime.Hour != 255)
        {
            var currentTime = new BacnetTime(
                (byte)localNow.Hour,
                (byte)localNow.Minute,
                (byte)localNow.Second,
                (byte)(localNow.Millisecond / 10));

            if (IsTimeBefore(currentTime, destination.FromTime) ||
                IsTimeBefore(destination.ToTime, currentTime))
            {
                return false;
            }
        }

        return destination.Transitions.BitCount <= transitionSlot || destination.Transitions[transitionSlot];
    }

    private static bool IsTimeBefore(BacnetTime a, BacnetTime b)
    {
        if (a.Hour != b.Hour) return a.Hour < b.Hour;
        if (a.Minute != b.Minute) return a.Minute < b.Minute;
        if (a.Second != b.Second) return a.Second < b.Second;
        return a.Hundredths < b.Hundredths;
    }
}
