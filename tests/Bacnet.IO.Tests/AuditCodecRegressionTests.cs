using System;
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

/// <summary>
/// Wire-level regression tests for the Bacnet.Core audit fixes.
/// </summary>
public class AuditCodecRegressionTests
{
    private static BacnetValue RoundTrip(BacnetValue value)
    {
        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetValueCodec.TryWriteApplicationValue(ref writer, value));
        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetValueCodec.TryReadApplicationValue(ref reader, out var decoded));
        Assert.Equal(0, reader.RemainingBytes);
        return decoded;
    }

    [Fact]
    public void Unsigned64_RoundTripsWithoutTruncation()
    {
        var decoded = RoundTrip(BacnetValue.FromUnsigned(0x1_0000_0001UL));
        Assert.True(decoded.TryGetUnsigned(out var value));
        Assert.Equal(0x1_0000_0001UL, value);
    }

    [Fact]
    public void Unsigned32_StillDecodesAsUint()
    {
        var decoded = RoundTrip(BacnetValue.FromUnsigned(1234u));
        Assert.Equal(1234u, Assert.IsType<uint>(decoded.RawValue));
    }

    [Fact]
    public void Signed64_RoundTripsWithoutTruncation()
    {
        var decoded = RoundTrip(BacnetValue.FromSigned(-0x1_0000_0001L));
        Assert.True(decoded.TryGetSigned(out var value));
        Assert.Equal(-0x1_0000_0001L, value);
    }

    [Fact]
    public void BitString65_RoundTrips()
    {
        var bits = BacnetBitString.CreateEmpty(65)
            .WithBitSet((int)BacnetObjectType.Device)
            .WithBitSet((int)BacnetObjectType.ColorTemperature);

        var decoded = RoundTrip(BacnetValue.FromBitString(bits));

        var result = Assert.IsType<BacnetBitString>(decoded.RawValue);
        Assert.Equal(bits, result);
        Assert.True(result[(int)BacnetObjectType.ColorTemperature]);
    }

    [Fact]
    public void PropertyStates_NewChoice_KeepsItsTag()
    {
        var state = BacnetPropertyStates.FromRaw(BacnetPropertyStatesChoice.EscalatorMode, 2);
        var buffer = new byte[16];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetPropertyStatesCodec.TryEncode(ref writer, state));

        // Context tag 51 needs an extended tag number: first octet 0xF9 (tag 15 + context + len 1), then 51.
        Assert.Equal(0xF9, buffer[0]);
        Assert.Equal(51, buffer[1]);

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetPropertyStatesCodec.TryDecode(ref reader, out var decoded));
        Assert.Equal(state, decoded);
    }

    [Fact]
    public void PropertyStates_TimerState_UsesTag43()
    {
        var state = BacnetPropertyStates.FromTimerState((BacnetTimerState)1);
        var buffer = new byte[16];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetPropertyStatesCodec.TryEncode(ref writer, state));
        Assert.Equal(43, buffer[1]);
    }

    [Fact]
    public void ElementError_RoundTrips()
    {
        var error = new BacnetElementError(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ValueOutOfRange), 2);
        var buffer = new byte[32];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetElementErrorCodec.TryEncode(ref writer, error));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetErrorPduBodyCodec.TryDecode(ref reader, BacnetConfirmedServiceChoice.CreateObject,
            out var plain, out var wpm, out var element));
        Assert.Equal(error.Error, plain);
        Assert.Null(wpm);
        Assert.Equal(error, element);
    }

    [Fact]
    public void ErrorBody_FallsBackToPlainError_ForListServices()
    {
        // Some peers answer AddListElement with a plain Error; it must still decode.
        var buffer = new byte[16];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetErrorCodec.TryEncode(ref writer, new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject)));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetErrorPduBodyCodec.TryDecode(ref reader, BacnetConfirmedServiceChoice.AddListElement,
            out var error, out _, out var element));
        Assert.Equal(BacnetErrorCode.UnknownObject, error.ErrorCode);
        Assert.Null(element);
    }

    [Fact]
    public void BuildElementErrorPayload_RejectsOtherServices()
    {
        var error = new BacnetElementError(new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.Other));
        Assert.Null(BacnetMessageBuilder.BuildElementErrorPayload(1, BacnetConfirmedServiceChoice.ReadProperty, error));
        Assert.NotNull(BacnetMessageBuilder.BuildElementErrorPayload(1, BacnetConfirmedServiceChoice.RemoveListElement, error));
    }
}
