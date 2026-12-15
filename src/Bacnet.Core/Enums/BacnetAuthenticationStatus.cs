namespace Bacnet.Core;


/// <summary>
/// Defines the current state of an authentication process.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetAuthenticationStatus : ushort
{
    /// <summary>The authentication process is not ready to proceed.</summary>
    NotReady = 0,

    /// <summary>The authentication process is ready to receive input.</summary>
    Ready = 1,

    /// <summary>The authentication process is currently disabled.</summary>
    Disabled = 2,

    /// <summary>The system is waiting for an authentication factor (e.g., card swipe or PIN).</summary>
    WaitingForAuthenticationFactor = 3,

    /// <summary>The system is waiting for a second person to provide accompaniment.</summary>
    WaitingForAccompaniment = 4,

    /// <summary>The system is waiting for secondary verification (e.g., biometric or remote approval).</summary>
    WaitingForVerification = 5,

    /// <summary>The authentication process is currently being evaluated or in progress.</summary>
    InProgress = 6
}

