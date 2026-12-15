namespace Bacnet.Core;

/// <summary>
/// Defines the specific state transition that a Timer object has undergone.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetTimerTransition : ushort
{
    /// <summary>No transition has occurred.</summary>
    None = 0,

    /// <summary>The timer has moved from an Idle state to a Running state.</summary>
    IdleToRunning = 1,

    /// <summary>The timer has moved from a Running state back to an Idle state.</summary>
    RunningToIdle = 2,

    /// <summary>The timer was already running and has been restarted or reloaded.</summary>
    RunningToRunning = 3,

    /// <summary>The timer has reached zero and transitioned from Running to Expired.</summary>
    RunningToExpired = 4,

    /// <summary>The timer was manually or logically forced into the Expired state.</summary>
    ForcedToExpired = 5,

    /// <summary>The timer has moved from an Expired state to an Idle state.</summary>
    ExpiredToIdle = 6,

    /// <summary>The timer has moved from an Expired state directly back to a Running state.</summary>
    ExpiredToRunning = 7
}

