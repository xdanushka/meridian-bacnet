using System.Buffers.Binary;

namespace Bacnet.Net.SC;

public readonly struct ScConnectPayload
{
    public ScConnectPayload(ScVmac vmac, Guid deviceUuid, ushort maxBvlcLength, ushort maxNpduLength)
    {
        Vmac = vmac;
        DeviceUuid = deviceUuid;
        MaxBvlcLength = maxBvlcLength;
        MaxNpduLength = maxNpduLength;
    }

    public ScVmac Vmac { get; }
    public Guid DeviceUuid { get; }
    public ushort MaxBvlcLength { get; }
    public ushort MaxNpduLength { get; }

    public static bool TryParse(ReadOnlySpan<byte> payload, out ScConnectPayload connectPayload)
    {
        connectPayload = default;
        if (payload.Length < ScConstants.ConnectPayloadLength)
        {
            return false;
        }

        var vmac = new ScVmac(payload);
        var deviceUuid = new Guid(payload.Slice(6, 16));
        var maxBvlc = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(22, 2));
        var maxNpdu = BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(24, 2));
        connectPayload = new ScConnectPayload(vmac, deviceUuid, maxBvlc, maxNpdu);
        return true;
    }

    public byte[] ToBytes()
    {
        var payload = new byte[ScConstants.ConnectPayloadLength];
        Vmac.WriteTo(payload);
        DeviceUuid.TryWriteBytes(payload.AsSpan(6, 16));
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(22, 2), MaxBvlcLength);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(24, 2), MaxNpduLength);
        return payload;
    }
}
