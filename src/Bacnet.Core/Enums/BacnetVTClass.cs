namespace Bacnet.Core;


/// <summary>
/// Defines the terminal emulation class used for Virtual Terminal (VT) services.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// </summary>
public enum BacnetVTClass : ushort
{
    /// <summary>The default BACnet terminal type.</summary>
    DefaultTerminal = 0,

    /// <summary>Standard ANSI X3.64 terminal emulation.</summary>
    AnsiX364 = 1,

    /// <summary>DEC VT52 terminal emulation.</summary>
    DecVt52 = 2,

    /// <summary>DEC VT100 terminal emulation.</summary>
    DecVt100 = 3,

    /// <summary>DEC VT220 terminal emulation.</summary>
    DecVt220 = 4,

    /// <summary>HP 700/94 terminal emulation.</summary>
    Hp70094 = 5,

    /// <summary>IBM 3130 terminal emulation.</summary>
    Ibm3130 = 6
}

