using System.Buffers.Binary;

namespace Bacnet.Net.SC;

/// <summary>
/// Details about a BVLC message that could not be decoded. Enough of the header is
/// kept so the receiver can decide whether a BVLC-Result NAK must be returned.
/// </summary>
public readonly record struct ScParseFailure(
    string Error,
    ushort ErrorCode,
    byte ErrorHeaderMarker,
    byte RawFunction,
    ushort MessageId,
    bool HeaderDecoded,
    bool HasOriginating,
    bool HasDestination,
    bool IsBroadcastDestination)
{
    /// <summary>
    /// Messages shorter than the fixed header are silently discarded (BACnet EA-001-4).
    /// </summary>
    public bool Discard => !HeaderDecoded;

    /// <summary>
    /// True when the standard requires a BVLC-Result NAK for this failed message:
    /// unicast (or connection-level) messages of request types and unknown functions.
    /// </summary>
    public bool RequiresNak
    {
        get
        {
            if (Discard || IsBroadcastDestination)
            {
                return false;
            }

            var function = (ScMessageFunction)RawFunction;
            return function is ScMessageFunction.ConnectRequest
                       or ScMessageFunction.DisconnectRequest
                       or ScMessageFunction.EncapsulatedNpdu
                       or ScMessageFunction.AddressResolution
                       or ScMessageFunction.AdvertisementSolicitation
                       or ScMessageFunction.HeartbeatRequest
                   || RawFunction > (byte)ScMessageFunction.ProprietaryMessage;
        }
    }
}

public sealed class ScMessage
{
    private static readonly IReadOnlyList<ScHeaderOption> NoOptions = Array.Empty<ScHeaderOption>();

    public ScMessageFunction Function { get; init; }
    public ScControlFlags Control { get; init; }
    public ushort MessageId { get; init; }
    public ScVmac? Originating { get; init; }
    public ScVmac? Destination { get; init; }
    public IReadOnlyList<ScHeaderOption> DestinationOptions { get; init; } = NoOptions;
    public IReadOnlyList<ScHeaderOption> DataOptions { get; init; } = NoOptions;
    public ReadOnlyMemory<byte> Payload { get; init; }

    public bool IsBroadcast => Destination?.IsBroadcast == true;

    public static ScMessage CreateConnectionLevel(
        ScMessageFunction function,
        ReadOnlyMemory<byte> payload = default,
        ushort? messageId = null)
    {
        return new ScMessage
        {
            Function = function,
            Control = ScControlFlags.None,
            MessageId = messageId ?? ScMessageIdGenerator.Next(),
            Payload = payload
        };
    }

    public static ScMessage CreateConnectRequest(
        ScVmac vmac,
        Guid deviceUuid,
        ushort maxBvlcLength = ScConstants.DefaultMaxBvlcLength,
        ushort maxNpduLength = ScConstants.DefaultMaxNpduLength,
        ushort? messageId = null)
    {
        var payload = new ScConnectPayload(vmac, deviceUuid, maxBvlcLength, maxNpduLength);
        return CreateConnectionLevel(ScMessageFunction.ConnectRequest, payload.ToBytes(), messageId);
    }

    public static ScMessage CreateConnectAccept(
        ScVmac hubVmac,
        Guid hubDeviceUuid,
        ushort maxBvlcLength,
        ushort maxNpduLength,
        ushort messageId)
    {
        var payload = new ScConnectPayload(hubVmac, hubDeviceUuid, maxBvlcLength, maxNpduLength);
        return CreateConnectionLevel(ScMessageFunction.ConnectAccept, payload.ToBytes(), messageId);
    }

    public static ScMessage CreateBvlcResultNak(
        ScMessageFunction forFunction,
        ushort errorClass,
        ushort errorCode,
        ushort messageId,
        string? errorDetails = null,
        byte errorHeaderMarker = 0)
    {
        var payload = new ScBvlcResultPayload(
            forFunction,
            errorHeaderMarker,
            errorClass,
            errorCode,
            errorDetails);
        return CreateConnectionLevel(ScMessageFunction.BvlcResult, payload.ToBytes(), messageId);
    }

    public static ScMessage CreateEncapsulatedNpdu(
        ScVmac? originating,
        ScVmac? destination,
        ReadOnlyMemory<byte> npdu,
        ushort? messageId = null)
    {
        var control = ScControlFlags.None;
        if (originating != null)
        {
            control |= ScControlFlags.OriginatingVmac;
        }

        if (destination != null)
        {
            control |= ScControlFlags.DestinationVmac;
        }

        return new ScMessage
        {
            Function = ScMessageFunction.EncapsulatedNpdu,
            Control = control,
            MessageId = messageId ?? ScMessageIdGenerator.Next(),
            Originating = originating,
            Destination = destination,
            Payload = npdu
        };
    }

    /// <summary>
    /// Returns a copy of this message with new address fields. Message ID, header options
    /// and payload are preserved, which is what a hub does when it forwards a message.
    /// </summary>
    public ScMessage WithAddresses(ScVmac? originating, ScVmac? destination)
    {
        var control = Control & ~(ScControlFlags.OriginatingVmac | ScControlFlags.DestinationVmac);
        if (originating != null)
        {
            control |= ScControlFlags.OriginatingVmac;
        }

        if (destination != null)
        {
            control |= ScControlFlags.DestinationVmac;
        }

        return new ScMessage
        {
            Function = Function,
            Control = control,
            MessageId = MessageId,
            Originating = originating,
            Destination = destination,
            DestinationOptions = DestinationOptions,
            DataOptions = DataOptions,
            Payload = Payload
        };
    }

    public static bool TryParse(ReadOnlySpan<byte> buffer, out ScMessage message, out string? error)
    {
        var ok = TryDecode(buffer, out message, out var failure);
        error = ok ? null : failure.Error;
        return ok;
    }

    /// <summary>Decodes a BVLC message; on failure returns the details needed to build a BVLC-Result NAK.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> buffer, out ScMessage message, out ScParseFailure failure)
    {
        message = null!;
        failure = default;

        if (buffer.Length < ScConstants.MinHeaderLength)
        {
            failure = new ScParseFailure("Message is incomplete.", ScConstants.ErrorCodeMessageIncomplete, 0, 0, 0,
                HeaderDecoded: false, false, false, false);
            return false;
        }

        var rawFunction = buffer[0];
        var control = (ScControlFlags)buffer[1];
        var messageId = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2, 2));
        var hasOriginating = control.HasFlag(ScControlFlags.OriginatingVmac);
        var hasDestination = control.HasFlag(ScControlFlags.DestinationVmac);
        var offset = ScConstants.MinHeaderLength;

        ScVmac? originating = null;
        ScVmac? destination = null;

        ScParseFailure Fail(string text, ushort code, byte marker = 0) => new(
            text,
            code,
            marker,
            rawFunction,
            messageId,
            HeaderDecoded: true,
            hasOriginating,
            hasDestination,
            destination?.IsBroadcast == true);

        if (hasOriginating)
        {
            if (buffer.Length < offset + ScConstants.VmacLength)
            {
                failure = Fail("Missing originating VMAC.", ScConstants.ErrorCodeMessageIncomplete);
                return false;
            }

            originating = new ScVmac(buffer.Slice(offset, ScConstants.VmacLength));
            offset += ScConstants.VmacLength;
        }

        if (hasDestination)
        {
            if (buffer.Length < offset + ScConstants.VmacLength)
            {
                failure = Fail("Missing destination VMAC.", ScConstants.ErrorCodeMessageIncomplete);
                return false;
            }

            destination = new ScVmac(buffer.Slice(offset, ScConstants.VmacLength));
            offset += ScConstants.VmacLength;
        }

        if (rawFunction > (byte)ScMessageFunction.ProprietaryMessage)
        {
            failure = Fail("Unknown BVLC function.", ScConstants.ErrorCodeBvlcFunctionUnknown);
            return false;
        }

        if ((control & ~(ScControlFlags.DataOptions | ScControlFlags.DestinationOptions |
                         ScControlFlags.DestinationVmac | ScControlFlags.OriginatingVmac)) != 0)
        {
            failure = Fail("Reserved control bits are not zero.", ScConstants.ErrorCodeHeaderEncodingError);
            return false;
        }

        IReadOnlyList<ScHeaderOption> destinationOptions = NoOptions;
        if (control.HasFlag(ScControlFlags.DestinationOptions))
        {
            if (!ScHeaderOption.TryParseList(buffer, ref offset, out var list, out var marker, out var optionError))
            {
                failure = Fail(optionError ?? "Invalid destination options.", ScConstants.ErrorCodeHeaderEncodingError, marker);
                return false;
            }

            destinationOptions = list;
        }

        IReadOnlyList<ScHeaderOption> dataOptions = NoOptions;
        if (control.HasFlag(ScControlFlags.DataOptions))
        {
            if (!ScHeaderOption.TryParseList(buffer, ref offset, out var list, out var marker, out var optionError))
            {
                failure = Fail(optionError ?? "Invalid data options.", ScConstants.ErrorCodeHeaderEncodingError, marker);
                return false;
            }

            dataOptions = list;
        }

        var payload = buffer.Length > offset
            ? buffer.Slice(offset).ToArray()
            : ReadOnlyMemory<byte>.Empty;

        message = new ScMessage
        {
            Function = (ScMessageFunction)rawFunction,
            Control = control,
            MessageId = messageId,
            Originating = originating,
            Destination = destination,
            DestinationOptions = destinationOptions,
            DataOptions = dataOptions,
            Payload = payload
        };
        return true;
    }

    public int GetEncodedLength()
    {
        var totalLength = ScConstants.MinHeaderLength + Payload.Length;
        if (Originating != null)
        {
            totalLength += ScConstants.VmacLength;
        }

        if (Destination != null)
        {
            totalLength += ScConstants.VmacLength;
        }

        foreach (var option in DestinationOptions)
        {
            totalLength += option.EncodedLength;
        }

        foreach (var option in DataOptions)
        {
            totalLength += option.EncodedLength;
        }

        return totalLength;
    }

    public byte[] ToBytes()
    {
        var buffer = new byte[GetEncodedLength()];
        buffer[0] = (byte)Function;

        var control = Control & ~(ScControlFlags.OriginatingVmac | ScControlFlags.DestinationVmac |
                                  ScControlFlags.DestinationOptions | ScControlFlags.DataOptions);
        if (Originating != null)
        {
            control |= ScControlFlags.OriginatingVmac;
        }

        if (Destination != null)
        {
            control |= ScControlFlags.DestinationVmac;
        }

        if (DestinationOptions.Count > 0)
        {
            control |= ScControlFlags.DestinationOptions;
        }

        if (DataOptions.Count > 0)
        {
            control |= ScControlFlags.DataOptions;
        }

        buffer[1] = (byte)control;
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(2, 2), MessageId);

        var offset = ScConstants.MinHeaderLength;
        if (Originating != null)
        {
            Originating.Value.WriteTo(buffer.AsSpan(offset, ScConstants.VmacLength));
            offset += ScConstants.VmacLength;
        }

        if (Destination != null)
        {
            Destination.Value.WriteTo(buffer.AsSpan(offset, ScConstants.VmacLength));
            offset += ScConstants.VmacLength;
        }

        offset = WriteOptions(buffer, offset, DestinationOptions);
        offset = WriteOptions(buffer, offset, DataOptions);

        if (!Payload.IsEmpty)
        {
            Payload.Span.CopyTo(buffer.AsSpan(offset));
        }

        return buffer;
    }

    private static int WriteOptions(byte[] buffer, int offset, IReadOnlyList<ScHeaderOption> options)
    {
        for (var i = 0; i < options.Count; i++)
        {
            offset += options[i].WriteTo(buffer.AsSpan(offset), more: i < options.Count - 1);
        }

        return offset;
    }
}
