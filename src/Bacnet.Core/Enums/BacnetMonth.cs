namespace Bacnet.Core.Enums;

/// <summary>
/// Month of the year for BACnet Date and WeekNDay types.
/// </summary>
public enum BacnetMonth : byte
{
    January = 1,
    February = 2,
    March = 3,
    April = 4,
    May = 5,
    June = 6,
    July = 7,
    August = 8,
    September = 9,
    October = 10,
    November = 11,
    December = 12,
    OddMonths = 13,
    EvenMonths = 14,
    Any = 255
}
