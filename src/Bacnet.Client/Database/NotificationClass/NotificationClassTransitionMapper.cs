using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

internal static class NotificationClassTransitionMapper
{
    /// <summary>Maps destination transition slot: 0=To-OffNormal, 1=To-Fault, 2=To-Normal.</summary>
    public static int GetTransitionSlot(BacnetEventState toState) =>
        toState switch
        {
            BacnetEventState.Offnormal or BacnetEventState.HighLimit or BacnetEventState.LowLimit => 0,
            BacnetEventState.Fault => 1,
            _ => 2
        };
}
