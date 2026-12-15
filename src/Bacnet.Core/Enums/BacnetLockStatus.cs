namespace Bacnet.Core;



/// <summary>Defines the hardware lock status for an access point.</summary>
public enum BacnetLockStatus : ushort
{
    Locked = 0,
    Unlocked = 1,
    LockFault = 2,
    Unused = 3,
    Unknown = 4
}
