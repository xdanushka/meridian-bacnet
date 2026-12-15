namespace Bacnet.Core;


/// <summary>
/// Defines the algorithm or criteria used to determine when a fault condition has occurred.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetFaultType : ushort
{
    /// <summary>No fault algorithm is specified.</summary>
    None = 0,

    /// <summary>Fault triggered by a specific value or change in a CharacterString property.</summary>
    FaultCharacterstring = 1,

    /// <summary>A vendor-specific extended fault type.</summary>
    FaultExtended = 2,

    /// <summary>Fault triggered by a change in a Life Safety object's reliability or state.</summary>
    FaultLifeSafety = 3,

    /// <summary>Fault triggered by an invalid or unexpected state in a multi-state or binary object.</summary>
    FaultState = 4,

    /// <summary>Fault triggered by a specific combination of bits in the Status_Flags property.</summary>
    FaultStatusFlags = 5,

    /// <summary>Fault triggered when an analog value is outside of a defined physical or logical range.</summary>
    FaultOutOfRange = 6,

    /// <summary>Fault triggered by an item being present (or absent) from a list property.</summary>
    FaultListed = 7
}

