namespace Bacnet.Core.Enums;

/// <summary>
/// Day of the week for BACnet Date and WeekNDay types.
/// </summary>
public enum BacnetDayOfWeek : byte
{
    Monday = 1,
    Tuesday = 2,
    Wednesday = 3,
    Thursday = 4,
    Friday = 5,
    Saturday = 6,
    Sunday = 7,
    Any = 255
}
