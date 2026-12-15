namespace Bacnet.Core;


/// <summary>
/// Defines the algorithm or criteria used to determine when an event has occurred.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetEventType : ushort
{
    /// <summary>Triggered by a change in specific bits of a bitstring value.</summary>
    ChangeOfBitstring = 0,

    /// <summary>Triggered by a change in the state of a multi-state or binary object.</summary>
    ChangeOfState = 1,

    /// <summary>Triggered by a change in an analog value exceeding a COV increment.</summary>
    ChangeOfValue = 2,

    /// <summary>Triggered when a commandable property fails to reach the commanded state.</summary>
    CommandFailure = 3,

    /// <summary>Triggered when a value exceeds limits that are relative to a setpoint.</summary>
    FloatingLimit = 4,

    /// <summary>Triggered when a value exceeds fixed high or low limits.</summary>
    OutOfRange = 5,

    /// <summary>complex-event-type (6). Defined by the standard; carries no BACnetEventParameters variant.</summary>
    ComplexEventType = 6,

    /// <summary>Triggered by a change in a Life Safety object's state or mode.</summary>
    ChangeOfLifeSafety = 8,

    /// <summary>A vendor-specific extended event type.</summary>
    Extended = 9,

    /// <summary>Triggered when a trend log buffer has reached a specific fill level.</summary>
    BufferReady = 10,

    /// <summary>Triggered when an unsigned integer value exceeds defined limits.</summary>
    UnsignedRange = 11,

    /// <summary>Triggered by an access control event (e.g., card swipe).</summary>
    AccessEvent = 13,

    /// <summary>Triggered when a double-precision floating point value is out of range.</summary>
    DoubleOutOfRange = 14,

    /// <summary>Triggered when a signed integer value is out of range.</summary>
    SignedOutOfRange = 15,

    /// <summary>Triggered when an unsigned integer value is out of range.</summary>
    UnsignedOutOfRange = 16,

    /// <summary>Triggered by a change in a character string value.</summary>
    ChangeOfCharacterstring = 17,

    /// <summary>Triggered by a change in the Status_Flags property.</summary>
    ChangeOfStatusFlags = 18,

    /// <summary>Triggered by a change in the Reliability property.</summary>
    ChangeOfReliability = 19,

    /// <summary>No event type specified.</summary>
    None = 20,

    /// <summary>Triggered by a change in a discrete value (e.g., an integer enumeration).</summary>
    ChangeOfDiscreteValue = 21,

    /// <summary>Triggered by specific transitions in a Timer object.</summary>
    ChangeOfTimer = 22
}
