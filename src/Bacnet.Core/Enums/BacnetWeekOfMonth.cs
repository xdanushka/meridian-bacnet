namespace Bacnet.Core.Enums;

/// <summary>
/// Week of the month for BACnet WeekNDay types.
/// </summary>
public enum BacnetWeekOfMonth : byte
{
    Days1to7 = 1,
    Days8to14 = 2,
    Days15to21 = 3,
    Days22to28 = 4,
    Days29to31 = 5,
    LastWeek = 6,
    Any = 7
}
