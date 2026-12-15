namespace Bacnet.Core;


/// <summary>
/// Defines the request sent to a program object to change its state.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetProgramRequest : ushort
{
    /// <summary>Request the program to enter the IDLE state and be ready for a command.</summary>
    Ready = 0,

    /// <summary>Request the device to load the program into memory.</summary>
    Load = 1,

    /// <summary>Request the program to begin execution.</summary>
    Run = 2,

    /// <summary>Request the program to stop execution immediately.</summary>
    Halt = 3,

    /// <summary>Request the program to reset and start execution from the beginning.</summary>
    Restart = 4,

    /// <summary>Request the device to remove the program from memory.</summary>
    Unload = 5
}

