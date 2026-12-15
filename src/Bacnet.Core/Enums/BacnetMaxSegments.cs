namespace Bacnet.Core;

/// <summary>
/// Encoded values for the max-segments-accepted field in a Confirmed Request PDU.
/// Maps the 3-bit encoded value (0..7) to the actual maximum segment count.
/// Defined in ASHRAE 135-2020 Clause 20.1.2.4.
/// </summary>
public enum BacnetMaxSegments : byte
{
    /// <summary>0 – Unspecified (no segmentation limit)</summary>
    Unspecified = 0,
    /// <summary>1 – 2 segments maximum</summary>
    Max2 = 1,
    /// <summary>2 – 4 segments maximum</summary>
    Max4 = 2,
    /// <summary>3 – 8 segments maximum</summary>
    Max8 = 3,
    /// <summary>4 – 16 segments maximum</summary>
    Max16 = 4,
    /// <summary>5 – 32 segments maximum</summary>
    Max32 = 5,
    /// <summary>6 – 64 segments maximum</summary>
    Max64 = 6,
    /// <summary>7 – More than 64 segments</summary>
    MoreThan64 = 7,
}
