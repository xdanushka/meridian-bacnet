namespace Bacnet.Core;

/// <summary>The current state of a Timer object.</summary>
public enum BacnetTimerState : byte
{
    Idle = 0,
    Running = 1,
    Expired = 2
}
