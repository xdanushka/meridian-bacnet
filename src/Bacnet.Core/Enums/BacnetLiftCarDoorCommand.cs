namespace Bacnet.Core;


/// <summary>
/// Defines the specific command to be sent to a lift car door.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetLiftCarDoorCommand : ushort
{
    /// <summary>No command is being issued.</summary>
    None = 0,

    /// <summary>Command the lift car door to open.</summary>
    Open = 1,

    /// <summary>Command the lift car door to close.</summary>
    Close = 2
}

