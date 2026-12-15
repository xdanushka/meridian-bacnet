namespace Bacnet.Net.SC;

/// <summary>
/// Compatibility helpers retained while callers migrate to <see cref="ScMessage"/>.
/// </summary>
public static class ScMessageCodec
{
    public const int HeaderLength = ScConstants.MinHeaderLength;

    public static bool TryEncode(
        Span<byte> buffer,
        ScMessageFunction function,
        ReadOnlySpan<byte> payload,
        out int bytesWritten)
    {
        bytesWritten = 0;
        var message = ScMessage.CreateConnectionLevel(function, payload.ToArray());
        var encoded = message.ToBytes();
        if (buffer.Length < encoded.Length)
        {
            return false;
        }

        encoded.CopyTo(buffer);
        bytesWritten = encoded.Length;
        return true;
    }

    public static bool TryDecode(
        ReadOnlySpan<byte> buffer,
        out ScMessageFunction function,
        out ReadOnlySpan<byte> payload)
    {
        function = ScMessageFunction.BvlcResult;
        payload = ReadOnlySpan<byte>.Empty;

        if (!ScMessage.TryParse(buffer, out var message, out _))
        {
            return false;
        }

        function = message.Function;
        payload = message.Payload.Span;
        return true;
    }

    public static byte[] EncodeConnectRequest(
        ReadOnlySpan<byte> vmac,
        Guid deviceUuid,
        ushort maxBvlcLength = ScConstants.DefaultMaxBvlcLength,
        ushort maxNpduLength = ScConstants.DefaultMaxNpduLength)
    {
        return ScMessage.CreateConnectRequest(new ScVmac(vmac), deviceUuid, maxBvlcLength, maxNpduLength).ToBytes();
    }

    public static bool TryDecodeConnectAccept(ReadOnlySpan<byte> payload, out ReadOnlySpan<byte> peerVmac)
    {
        peerVmac = ReadOnlySpan<byte>.Empty;
        if (!ScConnectPayload.TryParse(payload, out var connectPayload))
        {
            return false;
        }

        peerVmac = connectPayload.Vmac.ToArray();
        return true;
    }
}
