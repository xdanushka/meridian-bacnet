namespace Bacnet.Net.SC;

public static class ScConstants
{
    public const string HubSubProtocol = "hub.bsc.bacnet.org";
    public const string DirectConnectSubProtocol = "dc.bsc.bacnet.org";

    public const int MinHeaderLength = 4;
    public const int VmacLength = 6;
    public const int ConnectPayloadLength = 26;

    public const ushort DefaultMaxBvlcLength = 65535;
    public const ushort DefaultMaxNpduLength = 4192;

    public const byte ErrorClassCommunication = 7;

    // BACnetErrorCode values used by BACnet/SC (ASHRAE 135 Clause 21).
    public const ushort ErrorCodeInconsistentParameters = 7;
    public const ushort ErrorCodeBvlcFunctionUnknown = 143;
    public const ushort ErrorCodeBvlcProprietaryFunctionUnknown = 144;
    public const ushort ErrorCodeHeaderEncodingError = 145;
    public const ushort ErrorCodeHeaderNotUnderstood = 146;
    public const ushort ErrorCodeMessageIncomplete = 147;
    public const ushort ErrorCodeNotABacnetScHub = 148;
    public const ushort ErrorCodePayloadExpected = 149;
    public const ushort ErrorCodeUnexpectedData = 150;
    public const ushort ErrorCodeNodeDuplicateVmac = 151;
}
