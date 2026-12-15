namespace Bacnet.Core;


/// <summary>
/// Defines the error state of a program object.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetProgramError : ushort
{
    /// <summary>The program is operating normally or has finished without error.</summary>
    Normal = 0,

    /// <summary>An attempt to load the program's executable code failed.</summary>
    LoadFailed = 1,

    /// <summary>An internal system error occurred that is not related to the program logic.</summary>
    Internal = 2,

    /// <summary>An error occurred within the program logic itself (e.g., divide by zero).</summary>
    Program = 3,

    /// <summary>An error occurred that does not fit into other categories.</summary>
    Other = 4
}

