namespace Bacnet.Net.SC;

/// <summary>
/// BACnet/SC BVLC functions (ASHRAE 135 Annex AB).
/// </summary>
public enum ScMessageFunction : byte
{
    BvlcResult = 0,
    EncapsulatedNpdu = 1,
    AddressResolution = 2,
    AddressResolutionAck = 3,
    Advertisement = 4,
    AdvertisementSolicitation = 5,
    ConnectRequest = 6,
    ConnectAccept = 7,
    DisconnectRequest = 8,
    DisconnectAck = 9,
    HeartbeatRequest = 10,
    HeartbeatAck = 11,
    ProprietaryMessage = 12
}

public enum ScPeerConnectionState
{
    Idle,
    AwaitingRequest,
    Connected,
    Disconnecting
}

public enum ScConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
    Disconnecting
}
