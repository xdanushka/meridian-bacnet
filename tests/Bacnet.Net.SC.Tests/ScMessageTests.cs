namespace Bacnet.Net.SC.Tests;

public class ScMessageTests
{
    private static readonly ScVmac A = new(1, 2, 3, 4, 5, 6);
    private static readonly ScVmac B = new(6, 5, 4, 3, 2, 1);

    [Fact]
    public void Encapsulated_npdu_round_trips_with_addresses()
    {
        var message = ScMessage.CreateEncapsulatedNpdu(A, B, new byte[] { 1, 0x20, 0xFF }, 0x1234);
        Assert.True(ScMessage.TryParse(message.ToBytes(), out var parsed, out var error), error);
        Assert.Equal(ScMessageFunction.EncapsulatedNpdu, parsed.Function);
        Assert.Equal(0x1234, parsed.MessageId);
        Assert.Equal(A, parsed.Originating);
        Assert.Equal(B, parsed.Destination);
        Assert.Equal(new byte[] { 1, 0x20, 0xFF }, parsed.Payload.ToArray());
    }

    [Fact]
    public void Header_options_round_trip()
    {
        var message = new ScMessage
        {
            Function = ScMessageFunction.EncapsulatedNpdu,
            MessageId = 7,
            Destination = B,
            DestinationOptions = [new ScHeaderOption(ScHeaderOption.TypeProprietary, true, new byte[] { 0x01, 0x04, 0x09, 0xAA })],
            DataOptions = [new ScHeaderOption(ScHeaderOption.TypeSecurePath, false, ReadOnlyMemory<byte>.Empty)],
            Payload = new byte[] { 1, 0 }
        };

        var bytes = message.ToBytes();
        Assert.Equal((byte)(ScControlFlags.DestinationVmac | ScControlFlags.DestinationOptions | ScControlFlags.DataOptions), bytes[1]);
        Assert.True(ScMessage.TryParse(bytes, out var parsed, out var error), error);
        var destinationOption = Assert.Single(parsed.DestinationOptions);
        Assert.True(destinationOption.MustUnderstand);
        Assert.Equal(ScHeaderOption.TypeProprietary, destinationOption.Type);
        Assert.Equal(new byte[] { 0x01, 0x04, 0x09, 0xAA }, destinationOption.Data.ToArray());
        var dataOption = Assert.Single(parsed.DataOptions);
        Assert.Equal(ScHeaderOption.TypeSecurePath, dataOption.Type);
        Assert.Equal(new byte[] { 1, 0 }, parsed.Payload.ToArray());
    }

    [Fact]
    public void Multiple_options_set_more_flag_on_all_but_last()
    {
        var message = new ScMessage
        {
            Function = ScMessageFunction.EncapsulatedNpdu,
            Destination = B,
            DataOptions =
            [
                new ScHeaderOption(ScHeaderOption.TypeSecurePath, false, ReadOnlyMemory<byte>.Empty),
                new ScHeaderOption(ScHeaderOption.TypeSecurePath, true, ReadOnlyMemory<byte>.Empty)
            ]
        };

        var bytes = message.ToBytes();
        Assert.Equal(0x81, bytes[10]);
        Assert.Equal(0x41, bytes[11]);
        Assert.True(ScMessage.TryParse(bytes, out var parsed, out _));
        Assert.Equal(2, parsed.DataOptions.Count);
    }

    [Fact]
    public void WithAddresses_keeps_message_id_options_and_payload()
    {
        var original = new ScMessage
        {
            Function = ScMessageFunction.EncapsulatedNpdu,
            MessageId = 0xBEEF,
            Destination = B,
            DataOptions = [new ScHeaderOption(ScHeaderOption.TypeSecurePath, false, ReadOnlyMemory<byte>.Empty)],
            Payload = new byte[] { 9, 9 }
        };

        var forwarded = original.WithAddresses(A, null);
        Assert.True(ScMessage.TryParse(forwarded.ToBytes(), out var parsed, out _));
        Assert.Equal(0xBEEF, parsed.MessageId);
        Assert.Equal(A, parsed.Originating);
        Assert.Null(parsed.Destination);
        Assert.Single(parsed.DataOptions);
        Assert.Equal(new byte[] { 9, 9 }, parsed.Payload.ToArray());
    }

    [Fact]
    public void Short_message_is_discarded_without_nak()
    {
        Assert.False(ScMessage.TryDecode(new byte[] { 1, 0, 0 }, out _, out var failure));
        Assert.True(failure.Discard);
        Assert.False(failure.RequiresNak);
    }

    [Fact]
    public void Unknown_function_requires_nak_with_bvlc_function_unknown()
    {
        Assert.False(ScMessage.TryDecode(new byte[] { 0x20, 0, 0x12, 0x34 }, out _, out var failure));
        Assert.Equal(ScConstants.ErrorCodeBvlcFunctionUnknown, failure.ErrorCode);
        Assert.Equal(0x1234, failure.MessageId);
        Assert.True(failure.RequiresNak);
    }

    [Fact]
    public void Truncated_option_is_header_encoding_error()
    {
        // Encapsulated-NPDU, dest VMAC + data options flag, option marker says "data follows" but no length.
        var frame = new byte[] { 0x01, 0x05, 0x00, 0x01, 6, 5, 4, 3, 2, 1, 0x3F };
        Assert.False(ScMessage.TryDecode(frame, out _, out var failure));
        Assert.Equal(ScConstants.ErrorCodeHeaderEncodingError, failure.ErrorCode);
        Assert.Equal(0x3F, failure.ErrorHeaderMarker);
        Assert.True(failure.RequiresNak);
    }

    [Fact]
    public void Broadcast_failure_does_not_require_nak()
    {
        var frame = new byte[] { 0x01, 0x05 | 0x10, 0x00, 0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
        Assert.False(ScMessage.TryDecode(frame, out _, out var failure));
        Assert.True(failure.IsBroadcastDestination);
        Assert.False(failure.RequiresNak);
    }

    [Fact]
    public void Error_codes_match_standard_values()
    {
        Assert.Equal(143, ScConstants.ErrorCodeBvlcFunctionUnknown);
        Assert.Equal(145, ScConstants.ErrorCodeHeaderEncodingError);
        Assert.Equal(146, ScConstants.ErrorCodeHeaderNotUnderstood);
        Assert.Equal(149, ScConstants.ErrorCodePayloadExpected);
        Assert.Equal(151, ScConstants.ErrorCodeNodeDuplicateVmac);
    }
}
