namespace Bacnet.Core;

/// <summary>
/// Reason codes for a BACnet Reject PDU.
/// Defined in ASHRAE 135-2020 as BACnetRejectReason.
/// </summary>
public enum BacnetRejectReason : byte
{
    /// <summary>0 – other</summary>
    Other = 0,
    /// <summary>1 – buffer-overflow</summary>
    BufferOverflow = 1,
    /// <summary>2 – inconsistent-parameters</summary>
    InconsistentParameters = 2,
    /// <summary>3 – invalid-parameter-data-type</summary>
    InvalidParameterDataType = 3,
    /// <summary>4 – invalid-tag</summary>
    InvalidTag = 4,
    /// <summary>5 – missing-required-parameter</summary>
    MissingRequiredParameter = 5,
    /// <summary>6 – parameter-out-of-range</summary>
    ParameterOutOfRange = 6,
    /// <summary>7 – too-many-arguments</summary>
    TooManyArguments = 7,
    /// <summary>8 – undefined-enumeration</summary>
    UndefinedEnumeration = 8,
    /// <summary>9 – unrecognized-service</summary>
    UnrecognizedService = 9,
    /// <summary>10 – invalid-data-encoding</summary>
    InvalidDataEncoding = 10,
}