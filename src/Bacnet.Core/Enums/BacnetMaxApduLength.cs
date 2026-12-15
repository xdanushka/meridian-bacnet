namespace Bacnet.Core;

/// <summary>
/// Encoded values for the max-apdu-length-accepted field in a Confirmed Request PDU.
/// Maps the 4-bit encoded value (0..15) to actual byte limits.
/// Defined in ASHRAE 135-2020 Clause 20.1.2.5.
/// </summary>
public enum BacnetMaxApduLength : byte
{
    /// <summary>0 – Up to 50 octets (minimum message size)</summary>
    OctetsUpTo50 = 0,
    /// <summary>1 – Up to 128 octets</summary>
    OctetsUpTo128 = 1,
    /// <summary>2 – Up to 206 octets (fits in a LonTalk frame)</summary>
    OctetsUpTo206 = 2,
    /// <summary>3 – Up to 480 octets (fits in an ARCNET frame)</summary>
    OctetsUpTo480 = 3,
    /// <summary>4 – Up to 1024 octets</summary>
    OctetsUpTo1024 = 4,
    /// <summary>5 – Up to 1476 octets (fits in an ISO 8802-3 / Ethernet frame)</summary>
    OctetsUpTo1476 = 5,
    // Values 6..15 are reserved.
}
