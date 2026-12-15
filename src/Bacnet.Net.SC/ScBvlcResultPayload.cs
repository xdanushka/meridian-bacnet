using System.Buffers.Binary;
using System.Text;

namespace Bacnet.Net.SC;

public readonly struct ScBvlcResultPayload
{
    public ScBvlcResultPayload(ScMessageFunction forFunction, bool isAck)
    {
        ForFunction = forFunction;
        IsAck = isAck;
    }

    public ScBvlcResultPayload(
        ScMessageFunction forFunction,
        byte errorHeaderMarker,
        ushort errorClass,
        ushort errorCode,
        string? errorDetails = null)
    {
        ForFunction = forFunction;
        IsAck = false;
        ErrorHeaderMarker = errorHeaderMarker;
        ErrorClass = errorClass;
        ErrorCode = errorCode;
        ErrorDetails = errorDetails;
    }

    public ScMessageFunction ForFunction { get; }
    public bool IsAck { get; }
    public bool IsNak => !IsAck;
    public byte ErrorHeaderMarker { get; }
    public ushort ErrorClass { get; }
    public ushort ErrorCode { get; }
    public string? ErrorDetails { get; }

    public static bool TryParse(ReadOnlySpan<byte> payload, out ScBvlcResultPayload result)
    {
        result = default;
        if (payload.Length < 2)
        {
            return false;
        }

        var forFunction = (ScMessageFunction)payload[0];
        var resultCode = payload[1];
        if (resultCode == 0)
        {
            result = new ScBvlcResultPayload(forFunction, isAck: true);
            return true;
        }

        if (payload.Length < 7)
        {
            return false;
        }

        var details = payload.Length > 7
            ? Encoding.UTF8.GetString(payload.Slice(7))
            : null;

        result = new ScBvlcResultPayload(
            forFunction,
            payload[2],
            BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(3, 2)),
            BinaryPrimitives.ReadUInt16BigEndian(payload.Slice(5, 2)),
            details);
        return true;
    }

    public byte[] ToBytes()
    {
        if (IsAck)
        {
            return [(byte)ForFunction, 0];
        }

        var detailsBytes = string.IsNullOrEmpty(ErrorDetails)
            ? Array.Empty<byte>()
            : Encoding.UTF8.GetBytes(ErrorDetails);

        var payload = new byte[7 + detailsBytes.Length];
        payload[0] = (byte)ForFunction;
        payload[1] = 1;
        payload[2] = ErrorHeaderMarker;
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(3, 2), ErrorClass);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(5, 2), ErrorCode);
        detailsBytes.CopyTo(payload.AsSpan(7));
        return payload;
    }
}
