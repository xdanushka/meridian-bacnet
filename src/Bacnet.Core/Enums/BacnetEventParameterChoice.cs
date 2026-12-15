namespace Bacnet.Core;

/// <summary>
/// Identifies the active CHOICE within a <see cref="BacnetEventParameter"/>.
/// Context tag numbers match the ASN.1 definition exactly.
/// </summary>
public enum BacnetEventParameterChoice : byte
{
    ChangeOfBitstring = 0,
    ChangeOfState = 1,
    ChangeOfValue = 2,
    CommandFailure = 3,
    FloatingLimit = 4,
    OutOfRange = 5,
    // 6 intentionally omitted (proprietary, not network-visible)
    // 7 deprecated
    ChangeOfLifeSafety = 8,
    Extended = 9,
    BufferReady = 10,
    UnsignedRange = 11,
    // 12 reserved
    AccessEvent = 13,
    DoubleOutOfRange = 14,
    SignedOutOfRange = 15,
    UnsignedOutOfRange = 16,
    ChangeOfCharacterstring = 17,
    ChangeOfStatusFlags = 18,
    // 19 intentionally omitted (change-of-reliability, no event parameters)
    None = 20,
    ChangeOfDiscreteValue = 21,
    ChangeOfTimer = 22,
}
