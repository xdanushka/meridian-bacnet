namespace Bacnet.Core;


/// <summary>
/// Defines the current execution state of a program object.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetProgramState : ushort
{
    /// <summary>The program is not loaded or is loaded but not yet running.</summary>
    Idle = 0,

    /// <summary>The program is currently being moved into executable memory.</summary>
    Loading = 1,

    /// <summary>The program logic is actively executing.</summary>
    Running = 2,

    /// <summary>The program is waiting for an external event or resource.</summary>
    Waiting = 3,

    /// <summary>The program has been stopped, either by request or due to an error.</summary>
    Halted = 4,

    /// <summary>The program is currently being removed from memory.</summary>
    Unloading = 5
}

