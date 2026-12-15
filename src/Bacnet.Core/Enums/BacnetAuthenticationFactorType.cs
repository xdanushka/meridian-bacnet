namespace Bacnet.Core;


/// <summary>
/// Defines the format and type of an authentication factor (e.g., card data, biometric, or PIN).
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetAuthenticationFactorType : ushort
{
    /// <summary>The authentication factor type is not defined.</summary>
    Undefined = 0,

    /// <summary>An error occurred while determining the factor type.</summary>
    Error = 1,

    /// <summary>A vendor-specific or custom format.</summary>
    Custom = 2,

    /// <summary>A simple 16-bit number.</summary>
    SimpleNumber16 = 3,

    /// <summary>A simple 32-bit number.</summary>
    SimpleNumber32 = 4,

    /// <summary>A simple 56-bit number.</summary>
    SimpleNumber56 = 5,

    /// <summary>A simple alphanumeric string.</summary>
    SimpleAlphaNumeric = 6,

    /// <summary>Standard ABA Track 2 magnetic stripe format.</summary>
    AbaTrack2 = 7,

    /// <summary>Standard 26-bit Wiegand format.</summary>
    Wiegand26 = 8,

    /// <summary>Standard 37-bit Wiegand format.</summary>
    Wiegand37 = 9,

    /// <summary>37-bit Wiegand format including a facility code.</summary>
    Wiegand37Facility = 10,

    /// <summary>Format with a 16-bit facility code and 32-bit card number.</summary>
    Facility16Card32 = 11,

    /// <summary>Format with a 32-bit facility code and 32-bit card number.</summary>
    Facility32Card32 = 12,

    /// <summary>Federal Agency Smart Card Number (FASC-N).</summary>
    FascN = 13,

    /// <summary>FASC-N encoded in Binary Coded Decimal (BCD).</summary>
    FascNBcd = 14,

    /// <summary>Large Federal Agency Smart Card Number.</summary>
    FascNLarge = 15,

    /// <summary>Large FASC-N encoded in BCD.</summary>
    FascNLargeBcd = 16,

    /// <summary>GSA 75-bit container format.</summary>
    Gsa75 = 17,

    /// <summary>Card Holder Unique Identifier (CHUID).</summary>
    Chuid = 18,

    /// <summary>Full Card Holder Unique Identifier.</summary>
    ChuidFull = 19,

    /// <summary>Globally Unique Identifier (GUID).</summary>
    Guid = 20,

    /// <summary>Common Biometric Exchange Formats Framework (CBEFF) Format A.</summary>
    CbeffA = 21,

    /// <summary>CBEFF Format B.</summary>
    CbeffB = 22,

    /// <summary>CBEFF Format C.</summary>
    CbeffC = 23,

    /// <summary>A user-provided password or PIN.</summary>
    UserPassword = 24
}

