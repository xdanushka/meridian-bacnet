namespace Bacnet.Net.Mstp;

/// <summary>MS/TP frame types (ASHRAE 135 Clause 9.3, extended frames Clause 9.10).</summary>
public enum MstpFrameType : byte
{
    Token = 0,
    PollForMaster = 1,
    ReplyToPollForMaster = 2,
    TestRequest = 3,
    TestResponse = 4,
    BacnetDataExpectingReply = 5,
    BacnetDataNotExpectingReply = 6,
    ReplyPostponed = 7,

    /// <summary>COBS-encoded data frame, expecting a reply (Clause 9.10).</summary>
    BacnetExtendedDataExpectingReply = 32,

    /// <summary>COBS-encoded data frame, not expecting a reply (Clause 9.10).</summary>
    BacnetExtendedDataNotExpectingReply = 33,

    /// <summary>COBS-encoded IPv6 over MS/TP (Annex U); received and ignored.</summary>
    Ipv6Encapsulation = 34
}

public static class MstpFrameTypes
{
    /// <summary>Frame types whose data field is COBS-encoded with a CRC-32K.</summary>
    public static bool IsCobs(MstpFrameType type) => (byte)type is >= 32 and <= 127;

    public static bool IsData(MstpFrameType type) => type is
        MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetDataNotExpectingReply or
        MstpFrameType.BacnetExtendedDataExpectingReply or MstpFrameType.BacnetExtendedDataNotExpectingReply;

    public static bool ExpectsReply(MstpFrameType type) => type is
        MstpFrameType.BacnetDataExpectingReply or MstpFrameType.BacnetExtendedDataExpectingReply;

    public static bool IsProprietary(MstpFrameType type) => (byte)type >= 128;
}

/// <summary>Protocol constants (ASHRAE 135 Clause 9.5.3 and Clause 6.2.6).</summary>
public static class MstpConstants
{
    public const byte Preamble1 = 0x55;
    public const byte Preamble2 = 0xFF;
    public const byte Broadcast = 255;
    public const byte MaxMasterAddress = 127;
    public const byte MaxSlaveAddress = 254;

    /// <summary>Header octets after the preamble: type, destination, source, length (2), header CRC.</summary>
    public const int HeaderLength = 6;

    /// <summary>Largest NPDU in a plain data frame (Max_APDU 480).</summary>
    public const int MaxNpduLength = 501;

    /// <summary>Largest NPDU in an extended (COBS) data frame (Max_APDU 1476).</summary>
    public const int MaxExtendedNpduLength = 1497;

    /// <summary>Largest length field accepted on receive (COBS data plus encoded CRC, minus two).</summary>
    public const int MaxFrameDataLength = 1600;

    /// <summary>Header CRC residue after receiving the CRC octet.</summary>
    public const byte HeaderCrcResidue = 0x55;

    /// <summary>Data CRC residue after receiving both CRC octets.</summary>
    public const ushort DataCrcResidue = 0xF0B8;

    /// <summary>COBS octets are XORed with this mask so that the encoded data never contains 0x55... 0x00.</summary>
    public const byte CobsMask = 0x55;

    /// <summary>Size of the COBS-encoded CRC-32K at the end of an extended frame.</summary>
    public const int CobsEncodedCrcLength = 5;

    /// <summary>Baud rates defined for MS/TP.</summary>
    public static readonly IReadOnlyList<int> StandardBaudRates = [9600, 19200, 38400, 57600, 76800, 115200];

    public const int DefaultBaudRate = 38400;

    // Counts (Clause 9.5.3)
    public const int Npoll = 50;
    public const int NretryToken = 1;
    public const int NminOctets = 4;
}
