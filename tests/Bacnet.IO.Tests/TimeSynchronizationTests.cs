using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.IO.Tests;

public class TimeSynchronizationTests
{
    [Fact]
    public void TimeSynchronizationCodec_RoundTrips()
    {
        var original = new BacnetUnconfirmedServiceRequest.TimeSynchronization(
            BacnetDateTime.FromDateTime(new DateTime(2026, 3, 15, 14, 30, 45, 120)));

        var buffer = new byte[32];
        var writer = new BacnetWriter(buffer);
        Assert.True(TimeSynchronization.TryEncode(ref writer, original));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(TimeSynchronization.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(original.Time, decoded!.Time);
    }

    [Fact]
    public void UtcTimeSynchronizationCodec_RoundTrips()
    {
        var original = new BacnetUnconfirmedServiceRequest.UtcTimeSynchronization(
            BacnetDateTime.FromDateTime(new DateTime(2026, 3, 15, 9, 0, 0, DateTimeKind.Utc)));

        var buffer = new byte[32];
        var writer = new BacnetWriter(buffer);
        Assert.True(UtcTimeSynchronization.TryEncode(ref writer, original));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(UtcTimeSynchronization.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(original.Time, decoded!.Time);
    }

    [Fact]
    public void BuildTimeSynchronizationPayload_DecodesWithMessageBuilder()
    {
        var expected = BacnetDateTime.FromDateTime(new DateTime(2026, 7, 4, 8, 15, 30));
        var payload = BacnetMessageBuilder.BuildTimeSynchronizationPayload(expected);
        Assert.NotNull(payload);

        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLength));
        var apdu = payload.AsMemory(npduLength);

        Assert.True(BacnetMessageBuilder.TryDecodeTimeSynchronization(apdu, out var request));
        Assert.NotNull(request);
        Assert.Equal(expected, request!.Time);
    }

    [Fact]
    public void BuildUtcTimeSynchronizationPayload_DecodesWithMessageBuilder()
    {
        var expected = BacnetDateTime.FromDateTime(new DateTime(2026, 7, 4, 12, 0, 0, DateTimeKind.Utc));
        var payload = BacnetMessageBuilder.BuildUtcTimeSynchronizationPayload(expected);
        Assert.NotNull(payload);

        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLength));
        var apdu = payload.AsMemory(npduLength);

        Assert.True(BacnetMessageBuilder.TryDecodeUtcTimeSynchronization(apdu, out var request));
        Assert.NotNull(request);
        Assert.Equal(expected, request!.Time);
    }
}
