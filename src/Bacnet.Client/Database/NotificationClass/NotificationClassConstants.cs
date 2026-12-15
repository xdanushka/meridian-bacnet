using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

public static class NotificationClassConstants
{
    public static readonly BacnetBitString AllValidDays =
        BacnetBitString.FromBits(new[] { true, true, true, true, true, true, true });

    public static readonly BacnetBitString AllTransitions =
        BacnetBitString.FromBits(new[] { true, true, true });

    public static readonly BacnetTime FullDayFrom = new(0, 0, 0, 0);
    public static readonly BacnetTime FullDayTo = new(23, 59, 59, 99);

    public static BacnetDestination CreateMandatedDefaultBroadcastEntry() =>
        new(
            AllValidDays,
            FullDayFrom,
            FullDayTo,
            new BacnetRecipient(BacnetAddress.CreateBroadcast()),
            processIdentifier: 0,
            issueConfirmedNotifications: false,
            AllTransitions);
}
