namespace Bacnet.Net.SC.Hub;

public enum ScFrameDirection
{
    /// <summary>Frame received by the hub from a node.</summary>
    Received = 0,

    /// <summary>Frame sent by the hub to a node.</summary>
    Sent = 1
}

/// <summary>A raw BVLC frame seen by the hub.</summary>
public readonly record struct ScFrameEvent(
    DateTime TimestampUtc,
    ScFrameDirection Direction,
    string SessionId,
    ScVmac? PeerVmac,
    string? RemoteEndPoint,
    ReadOnlyMemory<byte> Frame);

/// <summary>
/// Receives a copy of every frame the hub receives or sends. Called on the hub's I/O
/// paths, so implementations must return quickly and must not block or throw.
/// The frame memory is only valid during the call; copy it to keep it.
/// </summary>
public interface IScFrameObserver
{
    void OnFrame(in ScFrameEvent frame);
}
